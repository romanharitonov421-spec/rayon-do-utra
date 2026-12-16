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
        -- The account balance is the sum of its immutable receipts.
        query([[CREATE TABLE IF NOT EXISTS rdu_credits (
            id INTEGER PRIMARY KEY AUTOINCREMENT, recipient INTEGER NOT NULL,
            amount INTEGER NOT NULL CHECK(amount > 0), created INTEGER NOT NULL,
            description TEXT NOT NULL, issuer INTEGER NOT NULL DEFAULT 0
        )]])
        query("CREATE INDEX IF NOT EXISTS rdu_recipient ON rdu_credits(recipient,id)")
        query("CREATE INDEX IF NOT EXISTS rdu_issuer ON rdu_credits(issuer,created)")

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
                if not credit(ply, rank.salary, "Оклад · " .. rank.name, update) then return end
            elseif not oneChange(update) then return end
            clock.seconds = remainder
            clock.pending = clock.pending - delta
        end

        hook.Add("KeyPress", "RDU_ActiveDuty", function(ply)
            local clock = ply.rduClock
            if not clock or not ply:Alive() or game.GetMap() ~= RDU.map then return end
            local now = CurTime()
            if not clock.last or now > clock.activeUntil then
                settle(ply, now, false)
                clock.last = now
            end
            clock.activeUntil = now + 60
        end)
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

        concommand.Add("rdu_bank", function(ply)
            if not ready(ply, "rduNextBank") then return end
            settle(ply, CurTime(), false)
            local id = ply:GetNWInt("rdu_serial")
            local total = query("SELECT COALESCE(SUM(amount),0) AS balance FROM rdu_credits WHERE recipient=" .. id)
            local rows = query("SELECT * FROM rdu_credits WHERE recipient=" .. id .. " ORDER BY id DESC LIMIT " .. entries)
            local left = 0
            if commander(ply) then left = budget(id) end
            if not total or rows == false or not left then return ply:ChatPrint("Выписка недоступна.") end
            local clock = ply.rduClock
            net.Start("rdu_statement")
            net.WriteString(tostring(total[1].balance))
            net.WriteUInt(math.max(0, interval-clock.seconds-math.floor(clock.pending)), 10)
            net.WriteUInt(left, 9)
            net.WriteUInt(rows and #rows or 0, 4)
            for _, row in ipairs(rows or {}) do
                net.WriteString(os.date("!%d.%m %H:%M", tonumber(row.created)))
                net.WriteString(row.description)
                net.WriteUInt(tonumber(row.amount), 16)
            end
            net.Send(ply)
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
    row("DLabel", string.format("%s   ·   Оклад %d кр.   ·   Осталось %02d:%02d активности",
        rank.name, rank.salary, math.floor(remaining/60), remaining%60)):SetFont("RDU_Text")
    row("DButton", "Обновить выписку").DoClick = function() RunConsoleCommand("rdu_bank") end
    local count = net.ReadUInt(4)
    row("DLabel", count == 0 and "Зачислений пока нет" or "Последние зачисления   /   UTC"):SetFont("RDU_Text")
    for i=1,count do
        local date, memo, amount = net.ReadString(), net.ReadString(), net.ReadUInt(16)
        row("DLabel", date .. "    +" .. amount .. " кр.    " .. memo):SetFont("RDU_Text")
    end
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
