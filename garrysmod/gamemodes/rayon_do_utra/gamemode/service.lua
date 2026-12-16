local automaticLimit = 4 -- Sergeant
RDU.Ranks = {
    {name = "Кадет", flights = 0, salary = 60},
    {name = "Рядовой", flights = 1, salary = 75},
    {name = "Капрал", flights = 3, salary = 90},
    {name = "Сержант", flights = 6, salary = 110},
    {name = "Старшина", flights = 10, salary = 130},
    {name = "Лейтенант", flights = 15, salary = 155},
    {name = "Капитан", flights = 21, salary = 180}
}

local models = {
    "models/player/group03/male_07.mdl",
    "models/player/group03/female_02.mdl",
    "models/player/group03/male_04.mdl",
    "models/player/group03/female_06.mdl"
}

function RDU.Rank(flights, grade)
    for i = grade or automaticLimit, 1, -1 do
        if flights >= RDU.Ranks[i].flights then
            return RDU.Ranks[i], RDU.Ranks[i + 1], i
        end
    end
end

function RDU.ServiceRank(ply)
    return RDU.Rank(ply:GetNWInt("rdu_flights"), ply:GetNWInt("rdu_grade", automaticLimit))
end

function RDU.ReviewDue(ply)
    local _, upcoming, grade = RDU.ServiceRank(ply)
    local flights = ply:GetNWInt("rdu_flights")
    return upcoming ~= nil and grade >= automaticLimit and flights >= upcoming.flights
        and flights >= ply:GetNWInt("rdu_retry")
end

function RDU.Identity(ply)
    local id = ply:GetNWInt("rdu_serial", 0)
    if id == 0 then return ply:Nick() end
    return string.format("RG-%04d  %s", id, ply:GetNWString("rdu_name"))
end

local function validName(name)
    if #name > 36 or utf8.force(name) ~= name then return false end
    local length = utf8.len(name)
    if not length or length < 3 or length > 18 then return false end
    if name:find("^%-") or name:find("%-$") or name:find("%-%-") then return false end
    local hasLetter = false
    for _, code in utf8.codes(name) do
        if (code >= 65 and code <= 90) or (code >= 97 and code <= 122)
            or (code >= 1040 and code <= 1103) or code == 1025 or code == 1105 then
            hasLetter = true
        elseif code ~= 45 and (code < 48 or code > 57) then
            return false
        end
    end
    return hasLetter
end

if SERVER then
    local function query(statement)
        local result = sql.Query(statement)
        if result == false then
            ErrorNoHalt("[RDU] Service record: " .. sql.LastError() .. "\n")
        end
        return result
    end

    query([[CREATE TABLE IF NOT EXISTS rdu_service (
        serial INTEGER PRIMARY KEY AUTOINCREMENT,
        account TEXT UNIQUE NOT NULL,
        callsign TEXT NOT NULL,
        appearance INTEGER NOT NULL,
        flights INTEGER NOT NULL DEFAULT 0,
        platform INTEGER NOT NULL DEFAULT 0,
        corridor INTEGER NOT NULL DEFAULT 0
    )]])

    -- A NULL ceiling identifies records from 0.3, even after an interrupted upgrade.
    local columns = {}
    local schema = query("PRAGMA table_info(rdu_service)")
    if not schema then return end
    for _, column in ipairs(schema) do columns[column.name] = true end
    for _, field in ipairs({"grade", "retry", "officer", "jobs_won", "paid_seconds", "uniform", "badge", "profession"}) do
        if not columns[field] and query("ALTER TABLE rdu_service ADD COLUMN " .. field .. " INTEGER") == false then
            return
        end
    end
    local migration = "UPDATE rdu_service SET grade = CASE "
    for i = #RDU.Ranks, automaticLimit + 1, -1 do
        migration = migration .. string.format("WHEN flights >= %d THEN %d ", RDU.Ranks[i].flights, i)
    end
    if query(migration .. "ELSE " .. automaticLimit .. " END WHERE grade IS NULL") == false then return end

    local function account(ply)
        if ply:IsBot() then return end
        local id = ply:SteamID64()
        if not id or not id:match("^[1-9]%d+$") then return end
        return sql.SQLStr(id)
    end

    local function sync(ply, record)
        ply:SetNWString("rdu_name", record.callsign)
        ply:SetNWInt("rdu_flights", tonumber(record.flights))
        ply:SetNWInt("rdu_grade", tonumber(record.grade))
        ply:SetNWInt("rdu_retry", tonumber(record.retry) or 0)
        ply:SetNWBool("rdu_officer", tonumber(record.officer) == 1)
        local jobs = tonumber(record.jobs_won) or 0
        ply:SetNWInt("rdu_jobs_won", jobs)
        ply:SetNWInt("rdu_xp", (tonumber(record.platform) + tonumber(record.corridor)) * 50 + jobs * 25)
        ply:SetNWInt("rdu_serial", tonumber(record.serial))
        RDU.LoadCareer(ply, tonumber(record.profession) or 0)
        if not ply.rduClock then
            ply.rduClock = {seconds = tonumber(record.paid_seconds) or 0, pending = 0}
        end
        local base = models[tonumber(record.appearance)] or models[1]
        ply:SetNWString("rdu_base_model", base)
        ply:SetNWInt("rdu_uniform", tonumber(record.uniform) or 0)
        ply:SetNWInt("rdu_badge", tonumber(record.badge) or 0)
        local model = RDU.UniformModel(base, ply:GetNWInt("rdu_uniform"))
        if ply:GetModel() ~= model then ply:SetModel(model) end
    end

    function RDU.LoadRecord(ply)
        local id = account(ply)
        if not id then return end
        local rows = query("SELECT * FROM rdu_service WHERE account = " .. id)
        if rows == false then
            ply:ChatPrint("Не удалось открыть личное дело. Обратитесь к администратору.")
            return
        end
        if rows then sync(ply, rows[1]) end
        ply:SetNWBool("rdu_record_ready", true)
    end

    hook.Add("PlayerAuthed", "RDU_AccountReady", function(ply)
        if not ply:GetNWBool("rdu_record_ready") then RDU.LoadRecord(ply) end
    end)

    concommand.Add("rdu_register", function(ply, _, args)
        if not IsValid(ply) or ply:GetNWInt("rdu_serial") > 0 then return end
        local id = account(ply)
        if not id then return end
        local name, appearance = args[1] or "", tonumber(args[2])
        if not validName(name) or not models[appearance] then
            ply:ChatPrint("Выберите облик и позывной из 3–18 символов. Пример — Вега-7.")
            return
        end
        local platform = ply:GetPData("rdu_first_platform", "0") == "1" and 1 or 0
        local corridor = ply:GetPData("rdu_first_corridor", "0") == "1" and 1 or 0
        local result = query(string.format([[INSERT OR IGNORE INTO rdu_service
            (account, callsign, appearance, flights, platform, corridor, grade)
            VALUES (%s, %s, %d, %d, %d, %d, %d)]],
            id, sql.SQLStr(name), appearance, platform + corridor, platform, corridor, automaticLimit))
        if result == false then
            ply:ChatPrint("Ошибка сохранения. Повторите регистрацию.")
            return
        end
        RDU.LoadRecord(ply)
        if ply:GetNWInt("rdu_serial") > 0 then
            ply:ChatPrint("Личное дело открыто. " .. RDU.Identity(ply))
        end
    end)

    function RDU.CreditFlight(ply, route)
        local id = account(ply)
        if not id or ply:GetNWInt("rdu_serial") <= 0 then return false end
        local rewards = {
            platform = "platform = 1",
            corridor = "corridor = 1",
            duty = "jobs_won = COALESCE(jobs_won, 0) + 1"
        }
        if not rewards[route] then return false end
        local previous = RDU.ServiceRank(ply)
        local wasDue = RDU.ReviewDue(ply)
        local xp = ply:GetNWInt("rdu_xp")
        -- The service record and its payment must commit together.
        local update = "UPDATE rdu_service SET flights = flights + 1, " .. rewards[route] .. " WHERE account = " .. id
        if not RDU.PayMission(ply, route, update) then
            ply:ChatPrint("Сервер не смог сохранить вылет. Сообщите администратору.")
            return false
        end
        RDU.LoadRecord(ply)
        local current = RDU.ServiceRank(ply)
        if route == "duty" then
            ply:ChatPrint("+25 опыта за задание гарнизона.")
        elseif ply:GetNWInt("rdu_xp") > xp then
            ply:ChatPrint("+50 опыта за новый маршрут.")
        end
        if not wasDue and RDU.ReviewDue(ply) then
            ply:ChatPrint("Вы допущены к аттестации. Решение принимает командование.")
        elseif current ~= previous then
            ply:ChatPrint("Повышение по службе! Новое звание — " .. current.name .. ".")
        else
            ply:ChatPrint("Вылет засчитан. Всего в личном деле — " .. ply:GetNWInt("rdu_flights"))
        end
        return true
    end

    local function notify(actor, text)
        if IsValid(actor) then actor:ChatPrint(text) else print("[RDU] " .. text) end
    end

    local function findMember(serial)
        for _, member in ipairs(player.GetHumans()) do
            if member:GetNWInt("rdu_serial") > 0 and member:GetNWInt("rdu_serial") == serial then
                return member
            end
        end
    end

    include("careers.lua")(query)
    include("bank.lua")(query, findMember)

    -- Delegation belongs to the server console, independently of temporary platoon roles.
    concommand.Add("rdu_officer", function(actor, _, args)
        if IsValid(actor) then return end
        local serial, flag = tonumber(args[1]), tonumber(args[2])
        if not serial or serial < 1 or serial > 2147483647 or serial % 1 ~= 0
            or (flag ~= 0 and flag ~= 1) then
            return notify(actor, "rdu_officer <номер без RG-> <1 или 0>")
        end
        if query(string.format("UPDATE rdu_service SET officer=%d WHERE serial=%d", flag, serial)) == false then return end
        if tonumber(sql.QueryValue("SELECT changes()")) ~= 1 then
            return notify(actor, "Личное дело не найдено.")
        end
        local member = findMember(serial)
        if member then
            member:SetNWBool("rdu_officer", flag == 1)
            member:ChatPrint(flag == 1 and "Вам доступны аттестации в F1." or "Полномочия по аттестации отозваны.")
        end
        notify(actor, string.format("RG-%04d • полномочия: %d", serial, flag))
    end)

    concommand.Add("rdu_review", function(actor, _, args)
        if IsValid(actor) and not actor:IsSuperAdmin() and not actor:GetNWBool("rdu_officer") then
            return notify(actor, "Решение доступно только командованию.")
        end
        local target = findMember(tonumber(args[1]))
        if not target or target == actor then
            return notify(actor, "Выберите другого участника, который сейчас на сервере.")
        end
        local current, upcoming, grade = RDU.ServiceRank(target)
        local flights = target:GetNWInt("rdu_flights")
        if not RDU.ReviewDue(target) or tonumber(args[2]) ~= grade + 1 or tonumber(args[3]) ~= flights then
            return notify(actor, "Аттестация недоступна или данные изменились. Откройте F1 заново.")
        end
        local decision = args[4]
        if decision ~= "approve" and decision ~= "defer" then return end
        local approved = decision == "approve"
        local serial = target:GetNWInt("rdu_serial")
        local result = query(string.format([[UPDATE rdu_service SET grade=%d, retry=%d
            WHERE serial=%d AND grade=%d AND flights=%d AND COALESCE(retry,0)<=flights]],
            approved and grade + 1 or grade, approved and 0 or flights + 1, serial, grade, flights))
        if result == false or tonumber(sql.QueryValue("SELECT changes()")) ~= 1 then
            return notify(actor, "Решение не записано. Проверьте личное дело.")
        end
        RDU.LoadRecord(target)
        local outcome = approved and ("Присвоено звание «" .. upcoming.name .. "».")
            or "Повторная аттестация после следующего зачётного вылета."
        target:ChatPrint(outcome)
        notify(actor, RDU.Identity(target) .. " • " .. outcome)
        print("[RDU] Review", IsValid(actor) and actor:SteamID64() or "console", serial, current.name, decision, flights)
    end)

    function GM:ShowTeam(ply)
        ply:ConCommand("rdu_record")
    end
    return
end

include("careers.lua")
include("bank.lua")

local window
local function openRecord()
    if IsValid(window) then window:Remove() end
    local ply = LocalPlayer()
    local registered = ply:GetNWInt("rdu_serial") > 0
    window = vgui.Create("DFrame")
    window:SetSize(math.min(580, ScrW()-16), math.min(registered and 490 or 456, ScrH()-16))
    window:Center()
    window:SetTitle("")
    window:SetDraggable(false)
    window:MakePopup()
    window.Paint = function(_, w, h)
        draw.RoundedBox(6, 0, 0, w, h, Color(13,24,37,250))
    end

    local function row(kind, height, text)
        local widget = vgui.Create(kind, window)
        widget:Dock(TOP)
        widget:DockMargin(18, 5, 18, 0)
        widget:SetTall(height)
        if text then widget:SetText(text) end
        return widget
    end
    local function label(text, title)
        local line = row("DLabel", title and 38 or 24, text)
        line:SetFont(title and "RDU_Title" or "RDU_Text")
        line:SetTextColor(title and Color(122,225,240) or Color(229,234,239))
    end

    if registered then
        local flights = ply:GetNWInt("rdu_flights")
        local current, upcoming = RDU.ServiceRank(ply)
        label(RDU.Identity(ply), true)
        label(current.name .. "    /    Вылетов в зачёте: " .. flights)
        if RDU.ReviewDue(ply) then
            label("Аттестация на звание «" .. upcoming.name .. "» • ждём решения")
        elseif upcoming and ply:GetNWInt("rdu_retry") > flights then
            label("Повторная аттестация через один зачётный вылет.")
        elseif upcoming then
            label("Следующее звание: " .. upcoming.name .. "   ·   Осталось: " .. (upcoming.flights - flights))
        else
            label("Достигнуто высшее звание гарнизона.")
        end
        for i, rank in ipairs(RDU.Ranks) do
            local mark = rank == current and "   ◀" or ""
            label(rank.flights .. "   /   " .. rank.name .. "   ·   " .. rank.salary .. " кр." .. (i > automaticLimit and "   ·   аттестация" or "") .. mark)
        end
        row("DButton", 32, "Профессии   •   " .. RDU.CareerTitle(ply)).DoClick = function()
            window:Close()
            RunConsoleCommand("rdu_career")
        end
        row("DButton", 32, "Банк гарнизона   •   Магазин   •   Переводы").DoClick = function()
            window:Close()
            RunConsoleCommand("rdu_bank")
        end
        local retry = ply:GetNWInt("rdu_retry")
        local think = window.Think
        window.Think = function(self)
            think(self)
            if flights ~= ply:GetNWInt("rdu_flights") or retry ~= ply:GetNWInt("rdu_retry")
                or current ~= RDU.ServiceRank(ply) then openRecord() end
        end
        return
    end

    label("Регистрация в гарнизоне", true)
    label("Выберите облик и введите постоянный позывной.")
    local preview = row("DModelPanel", 127)
    local index = 1
    local function refresh()
        preview:SetModel(models[index])
        preview:SetCamPos(Vector(49,0,62))
        preview:SetLookAt(Vector(0,0,62))
        preview:SetFOV(28)
    end
    preview.LayoutEntity = function() end
    refresh()
    row("DButton", 28, "Сменить облик").DoClick = function()
        index = index % #models + 1
        refresh()
    end
    local entry = row("DTextEntry", 32)
    entry:SetFont("RDU_Text")
    entry:SetPlaceholderText("Например, Вега-7")
    local hint = row("DLabel", 26, "3–18 символов. Русские или латинские буквы, цифры и дефис.")
    hint:SetTextColor(Color(255,198,121))
    local submit = row("DButton", 36, "Создать персонажа и получить номер")
    function submit:DoClick()
        local name = entry:GetValue()
        if not validName(name) then
            hint:SetText("Проверьте длину и символы. Пример — Вега-7.")
            return
        end
        RunConsoleCommand("rdu_register", name, tostring(index))
        hint:SetText("Запрос отправлен. Если данные отклонены, проверьте чат.")
    end
    local frameThink = window.Think
    window.Think = function(self)
        frameThink(self)
        if ply:GetNWInt("rdu_serial") > 0 then self:Close() end
    end
end

concommand.Add("rdu_record", openRecord)
hook.Add("Think", "RDU_FirstRecord", function()
    local ply = LocalPlayer()
    if not IsValid(ply) or not ply:GetNWBool("rdu_record_ready") then return end
    hook.Remove("Think", "RDU_FirstRecord")
    if ply:GetNWInt("rdu_serial") == 0 then openRecord() end
end)
