include("shop.lua")
local interval = 15 * 60
local amounts = {25, 50, 100}
local reasons = {"Инициатива", "Помощь взводу", "Наставничество"}
local dailyLimit = 300
local entries = 8

local function commander(ply)
    return ply:GetNWBool("rdu_officer") or ply:IsSuperAdmin()
end

if SERVER then
    util.AddNetworkString("rdu_statement")
    return function(query, findMember)
        -- Keep the original credit history intact when upgrading existing accounts.
        query([[CREATE TABLE IF NOT EXISTS rdu_credits (
            id INTEGER PRIMARY KEY AUTOINCREMENT, recipient INTEGER NOT NULL,
            amount INTEGER NOT NULL CHECK(amount > 0), created INTEGER NOT NULL,
            description TEXT NOT NULL, issuer INTEGER NOT NULL DEFAULT 0
        )]])
        query("CREATE INDEX IF NOT EXISTS rdu_recipient ON rdu_credits(recipient,id)")
        query("CREATE INDEX IF NOT EXISTS rdu_issuer ON rdu_credits(issuer,created)")

        -- A transfer has one stored row. Both accounts see it with opposite signs.
        -- A purchase doubles as proof of ownership, unique per player and item.
        query([[CREATE TABLE IF NOT EXISTS rdu_spending (
            id INTEGER PRIMARY KEY AUTOINCREMENT, owner INTEGER NOT NULL,
            amount INTEGER NOT NULL CHECK(amount > 0), created INTEGER NOT NULL,
            item INTEGER, destination INTEGER, outgoing TEXT NOT NULL, incoming TEXT,
            UNIQUE(owner,item), CHECK((item IS NULL) <> (destination IS NULL)),
            CHECK(destination IS NULL OR destination <> owner)
        )]])
        query("CREATE INDEX IF NOT EXISTS rdu_outgoing ON rdu_spending(owner,id)")
        query("CREATE INDEX IF NOT EXISTS rdu_incoming ON rdu_spending(destination,id)")
        query([[CREATE VIEW IF NOT EXISTS rdu_ledger AS
            SELECT recipient, amount, created, description, id, 0 AS spending FROM rdu_credits
            UNION ALL SELECT owner, -amount, created, outgoing, id, 1 FROM rdu_spending
            UNION ALL SELECT destination, amount, created, incoming, id, 1 FROM rdu_spending
                WHERE destination IS NOT NULL]])

        local function oneChange(statement)
            if query(statement) == false then return false end
            local rows = query("SELECT changes() AS n")
            return rows and tonumber(rows[1].n) == 1
        end

        local function credit(ply, amount, description, update, issuer)
            local serial = ply:GetNWInt("rdu_serial")
            if serial <= 0 or query("SAVEPOINT rdu_payment") == false then return false end
            local ok = not update or oneChange(update)
            if ok then
                ok = oneChange(string.format([[INSERT INTO rdu_credits
                    (recipient,amount,created,description,issuer) VALUES (%d,%d,%d,%s,%d)]],
                    serial, amount, os.time(), sql.SQLStr(description), issuer or 0))
            end
            if not ok or query("RELEASE rdu_payment") == false then
                query("ROLLBACK TO rdu_payment")
                query("RELEASE rdu_payment")
                return false
            end
            ply:ChatPrint("[Банк] +" .. amount .. " кр. · " .. description)
            return true
        end

        function RDU.PayMission(ply, route, update)
            local title = {platform = "Вылет · платформа", corridor = "Вылет · коридор", duty = "Задание гарнизона"}
            return credit(ply, route == "duty" and 40 or 30, title[route], update)
        end

        -- Count only time covered by recent gameplay input. Save full minutes,
        -- and flush the remainder when a player leaves or the map shuts down.
        local function settle(ply, now, flush)
            local clock = ply.rduClock
            if not clock then return end
            if clock.last then
                local elapsed = math.max(0, math.min(now, clock.activeUntil) - clock.last)
                clock.pending = clock.pending + elapsed
                clock.last = now
            end
            local delta = math.floor(clock.pending)
            local total = clock.seconds + delta
            if delta == 0 or (not flush and delta < 60 and total < interval) then return end
            local due = total >= interval
            local remainder = due and total - interval or total
            local update = string.format([[UPDATE rdu_service SET paid_seconds=%d
                WHERE serial=%d AND COALESCE(paid_seconds,0)=%d]],
                remainder, ply:GetNWInt("rdu_serial"), clock.seconds)
            if due then
                local rank = RDU.ServiceRank(ply)
                local extra = RDU.CareerBonus(ply)
                local memo = "Оклад · " .. rank.name
                if extra > 0 then memo = memo .. " · " .. RDU.CareerTitle(ply) .. " +" .. extra end
                if not credit(ply, rank.salary + extra, memo, update) then return end
            elseif not oneChange(update) then return end
            clock.seconds = remainder
            clock.pending = clock.pending - delta
        end

        function RDU.RecordActivity(ply)
            local clock = ply.rduClock
            if not clock or not ply:Alive() or game.GetMap() ~= RDU.map then return end
            local now = CurTime()
            if not clock.last or now > clock.activeUntil then
                settle(ply, now, false)
                clock.last = now
            end
            clock.activeUntil = now + 60
        end
        hook.Add("KeyPress", "RDU_ActiveDuty", RDU.RecordActivity)
        local nextTick = 0
        hook.Add("Think", "RDU_Payroll", function()
            local now = CurTime()
            if now < nextTick then return end
            nextTick = now + 5
            for _, ply in ipairs(player.GetHumans()) do settle(ply, now, false) end
        end)
        hook.Add("PlayerDisconnected", "RDU_SaveHours", function(ply) settle(ply, CurTime(), true) end)
        hook.Add("ShutDown", "RDU_FlushHours", function()
            for _, ply in ipairs(player.GetHumans()) do settle(ply, CurTime(), true) end
        end)

        local function budget(issuer)
            local day = math.floor(os.time()/86400) * 86400
            local rows = query(string.format([[SELECT COALESCE(SUM(amount),0) AS spent
                FROM rdu_credits WHERE issuer=%d AND created>=%d]], issuer, day))
            if rows then return math.max(0, dailyLimit - tonumber(rows[1].spent)) end
        end

        local function ready(ply, field)
            if not IsValid(ply) or not ply.rduClock or ply:IsBot() then return false end
            if (ply[field] or 0) > CurTime() then return false end
            ply[field] = CurTime() + 0.5
            return true
        end

        concommand.Add("rdu_bonus", function(actor, _, args)
            if not ready(actor, "rduNextBonus") or not commander(actor) then return end
            local target = findMember(tonumber(args[1]))
            local amount, reason = tonumber(args[2]), reasons[tonumber(args[3])]
            if not target or target == actor or not target.rduClock then
                return actor:ChatPrint("Выберите другого игрока онлайн.")
            end
            if not table.HasValue(amounts, amount) or not reason then
                return actor:ChatPrint("Выберите сумму и основание премии в банке.")
            end
            local issuer = actor:GetNWInt("rdu_serial")
            local left = budget(issuer)
            if not left then return actor:ChatPrint("Не удалось проверить лимит.") end
            if amount > left then return actor:ChatPrint("Остаток на сегодня: " .. left .. " кр.") end
            local serial = target:GetNWInt("rdu_serial")
            local recent = query(string.format([[SELECT 1 FROM rdu_credits WHERE recipient=%d
                AND issuer>0 AND created>%d LIMIT 1]], serial, os.time() - interval))
            if recent == false then return actor:ChatPrint("Не удалось проверить выплаты.") end
            if recent then return actor:ChatPrint("Игрок уже получал премию командования за последние 15 минут.") end
            local memo = reason .. " · " .. RDU.Identity(actor)
            if not credit(target, amount, memo, nil, issuer) then return actor:ChatPrint("Премия не записана.") end
            actor:ChatPrint("Премия " .. amount .. " кр. · " .. RDU.Identity(target) .. " · Осталось " .. (left-amount) .. " кр.")
        end)

        local function statement(ply, shop)
            settle(ply, CurTime(), false)
            local id = ply:GetNWInt("rdu_serial")
            local total = query("SELECT COALESCE(SUM(amount),0) AS balance FROM rdu_ledger WHERE recipient=" .. id)
            local rows = query("SELECT * FROM rdu_ledger WHERE recipient=" .. id ..
                " ORDER BY created DESC, spending DESC, id DESC LIMIT " .. entries)
            local revision = query("SELECT COALESCE(MAX(id),0) AS rev FROM rdu_spending WHERE owner=" .. id)
            local owned = query("SELECT item FROM rdu_spending WHERE item IS NOT NULL AND owner=" .. id)
            local left = 0
            if commander(ply) then left = budget(id) end
            if not total or rows == false or not left or not revision or owned == false then
                return ply:ChatPrint("Выписка недоступна.")
            end
            local clock = ply.rduClock
            net.Start("rdu_statement")
            net.WriteString(tostring(total[1].balance))
            net.WriteUInt(math.max(0, interval-clock.seconds-math.floor(clock.pending)), 10)
            net.WriteUInt(left, 9)
            net.WriteUInt(rows and #rows or 0, 4)
            for _, row in ipairs(rows or {}) do
                net.WriteString(os.date("!%d.%m %H:%M", tonumber(row.created)))
                net.WriteString(row.description)
                net.WriteInt(tonumber(row.amount), 32)
            end
            net.WriteString(tostring(revision[1].rev))
            net.WriteBool(shop)
            net.WriteUInt(ply:GetNWInt("rdu_uniform"), 8)
            net.WriteUInt(ply:GetNWInt("rdu_badge"), 8)
            net.WriteUInt(owned and #owned or 0, 8)
            for _, row in ipairs(owned or {}) do net.WriteUInt(tonumber(row.item), 8) end
            net.Send(ply)
        end

        concommand.Add("rdu_bank", function(ply, _, args)
            if ready(ply, "rduNextBank") then statement(ply, args and args[1] == "shop" or false) end
        end)

        local function spend(ply, revision, amount, item, target, memo)
            if not revision or not revision:match("^%d+$") or #revision > 19 then return false end
            local owner = ply:GetNWInt("rdu_serial")
            local dest = target and target:GetNWInt("rdu_serial") or "NULL"
            local incoming = target and sql.SQLStr("От " .. RDU.Identity(ply)) or "NULL"
            -- Check the balance and last outgoing ID in the insert itself. A stale
            -- button or replay cannot debit an account for the same action twice.
            local ok = oneChange(string.format([[INSERT OR IGNORE INTO rdu_spending
                (owner,amount,created,item,destination,outgoing,incoming)
                SELECT %d,%d,%d,%s,%s,%s,%s
                WHERE (SELECT COALESCE(MAX(id),0) FROM rdu_spending WHERE owner=%d)=%s
                AND (SELECT COALESCE(SUM(amount),0) FROM rdu_ledger WHERE recipient=%d)>=%d]],
                owner, amount, os.time(), item or "NULL", dest, sql.SQLStr(memo), incoming,
                owner, revision, owner, amount))
            if not ok then ply:ChatPrint("Списание не выполнено. Обновите выписку и проверьте баланс.") end
            return ok
        end

        concommand.Add("rdu_transfer", function(ply, _, args)
            if not ready(ply, "rduNextSpend") then return end
            local target = findMember(tonumber(args[1]))
            if not target or target == ply or not target.rduClock then
                return ply:ChatPrint("Для перевода нужен другой игрок онлайн.")
            end
            local amount = RDU.TransferAmount(args[2])
            if not amount then return ply:ChatPrint("Введите целое число от 1 до 10 000.") end
            local memo = "Кому " .. RDU.Identity(target)
            if spend(ply, args[3], amount, nil, target, memo) then
                ply:ChatPrint("[Банк] −" .. amount .. " кр. · " .. memo)
                target:ChatPrint("[Банк] +" .. amount .. " кр. · От " .. RDU.Identity(ply))
            end
            statement(ply, false)
        end)

        concommand.Add("rdu_shop", function(ply, _, args)
            local action, key = args[1], tonumber(args[2])
            if not ready(ply, action == "buy" and "rduNextSpend" or "rduNextWear") then return end
            local item = RDU.Catalog[key]
            if not item then return end
            local owner = ply:GetNWInt("rdu_serial")
            if action == "buy" then
                if spend(ply, args[3], item.price, key, nil, "Магазин · " .. item.name) then
                    ply:ChatPrint("В гардероб добавлено: " .. item.name)
                end
            elseif action == "wear" or action == "reset" then
                local update = string.format("UPDATE rdu_service SET %s=%d WHERE serial=%d",
                    item.slot, action == "reset" and 0 or key, owner)
                if action == "wear" then
                    update = update .. string.format(" AND EXISTS(SELECT 1 FROM rdu_spending WHERE owner=%d AND item=%d)",owner,key)
                end
                if not oneChange(update) then return ply:ChatPrint("Не удалось сменить облик. Проверьте гардероб.") end
                RDU.LoadRecord(ply)
            else return end
            statement(ply, true)
        end)
    end
end

local panel
net.Receive("rdu_statement", function()
    local balance, remaining, left = net.ReadString(), net.ReadUInt(10), net.ReadUInt(9)
    local me = LocalPlayer()
    if IsValid(panel) then panel:Remove() end
    panel = vgui.Create("DFrame")
    panel:SetTitle("Банк гарнизона   /   " .. RDU.Identity(me))
    panel:SetSize(math.min(660, ScrW()-20), math.min(604, ScrH()-20))
    panel:Center()
    panel:MakePopup()
    local scroll = vgui.Create("DScrollPanel", panel)
    scroll:Dock(FILL)
    local function row(class, text)
        local item = scroll:Add(class)
        item:Dock(TOP)
        item:DockMargin(12,5,12,0)
        item:SetTall(26)
        item:SetText(text)
        if class == "DLabel" then
            item:SetWrap(true)
            item:SetAutoStretchVertical(true)
        end
        return item
    end
    local header = row("DLabel", "Баланс   ·   " .. balance .. " кр.")
    header:SetTall(38)
    header:SetFont("RDU_Title")
    header:SetTextColor(Color(122,225,240))
    local rank = RDU.ServiceRank(me)
    local extra = RDU.CareerBonus(me)
    row("DLabel", string.format("%s   ·   %d + %d = %d кр.   ·   Осталось %02d:%02d активности",
        rank.name, rank.salary, extra, rank.salary + extra, math.floor(remaining/60), remaining%60)):SetFont("RDU_Text")
    row("DButton", "Обновить выписку").DoClick = function() RunConsoleCommand("rdu_bank") end
    local count = net.ReadUInt(4)
    local history = {}
    for i=1,count do
        local date, memo, amount = net.ReadString(), net.ReadString(), net.ReadInt(32)
        history[i] = string.format("%s    %+d кр.    %s", date, amount, memo)
    end
    local revision, shop = net.ReadString(), net.ReadBool()
    local equipped = {uniform=net.ReadUInt(8), badge=net.ReadUInt(8)}
    local owned = {}
    for i=1,net.ReadUInt(8) do owned[net.ReadUInt(8)] = true end
    local function wardrobe()
        panel:Close()
        RDU.OpenShop(tonumber(balance), revision, owned, equipped)
    end
    if shop then return wardrobe() end
    row("DButton", "Магазин и гардероб").DoClick = wardrobe
    row("DButton", "Перевести кредиты").DoClick = function()
        RDU.OpenTransfer(tonumber(balance), revision)
    end
    row("DLabel", count == 0 and "Операций пока нет" or "Последние операции   /   UTC"):SetFont("RDU_Text")
    for _, text in ipairs(history) do row("DLabel", text):SetFont("RDU_Text") end
    if not commander(me) then return end
    row("DLabel", "Премия командования   ·   Доступно до 00:00 UTC: " .. left .. " кр."):SetFont("RDU_Text")
    if left == 0 then return end
    row("DLabel", "Один игрок может получить одну премию командования за 15 минут.")
    local recipient, amount, reason
    local target = row("DComboBox", "Выберите получателя")
    for _, p in ipairs(player.GetHumans()) do
        local id = p:GetNWInt("rdu_serial")
        if p ~= me and id > 0 then target:AddChoice(RDU.Identity(p), id) end
    end
    local sums = row("DComboBox", "Сумма")
    for _, n in ipairs(amounts) do if n <= left then sums:AddChoice(n .. " кр.", n) end end
    local reasonsBox = row("DComboBox", "Основание")
    for i, name in ipairs(reasons) do reasonsBox:AddChoice(name, i) end
    local issue = row("DButton", "Выдать премию")
    issue:SetEnabled(false)
    local function update() issue:SetEnabled(recipient and amount and reason and true or false) end
    target.OnSelect = function(_, _, _, id) recipient = id update() end
    sums.OnSelect = function(_, _, _, n) amount = n update() end
    reasonsBox.OnSelect = function(_, _, _, i) reason = i update() end
    issue.DoClick = function()
        issue:SetEnabled(false)
        RunConsoleCommand("rdu_bonus", tostring(recipient), tostring(amount), tostring(reason))
        panel:Close()
    end
end)
