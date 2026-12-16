-- Rank is derived from completed sorties so it cannot drift from the service record.
RDU.Ranks = {
    {name = "Кадет", flights = 0},
    {name = "Рядовой", flights = 1},
    {name = "Капрал", flights = 3},
    {name = "Сержант", flights = 6},
    {name = "Старшина", flights = 10},
    {name = "Лейтенант", flights = 15},
    {name = "Капитан", flights = 21}
}

local models = {
    "models/player/group03/male_07.mdl",
    "models/player/group03/female_02.mdl",
    "models/player/group03/male_04.mdl",
    "models/player/group03/female_06.mdl"
}

function RDU.Rank(flights)
    for i = #RDU.Ranks, 1, -1 do
        if flights >= RDU.Ranks[i].flights then
            return RDU.Ranks[i], RDU.Ranks[i + 1]
        end
    end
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

    local function account(ply)
        if ply:IsBot() then return end
        local id = ply:SteamID64()
        if not id or not id:match("^[1-9]%d+$") then return end
        return sql.SQLStr(id)
    end

    local function sync(ply, record)
        ply:SetNWString("rdu_name", record.callsign)
        ply:SetNWInt("rdu_flights", tonumber(record.flights))
        ply:SetNWInt("rdu_xp", (tonumber(record.platform) + tonumber(record.corridor)) * 50)
        ply:SetNWInt("rdu_serial", tonumber(record.serial))
        ply:SetModel(models[tonumber(record.appearance)] or models[1])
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
            (account, callsign, appearance, flights, platform, corridor)
            VALUES (%s, %s, %d, %d, %d, %d)]],
            id, sql.SQLStr(name), appearance, platform + corridor, platform, corridor))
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
        if not id or (route ~= "platform" and route ~= "corridor") then return false end
        local previous = RDU.Rank(ply:GetNWInt("rdu_flights"))
        local xp = ply:GetNWInt("rdu_xp")
        -- Commit the route and flight counter together, including repeat flights.
        local result = query("UPDATE rdu_service SET flights = flights + 1, "
            .. route .. " = 1 WHERE account = " .. id)
        if result == false then
            ply:ChatPrint("Сервер не смог сохранить вылет. Сообщите администратору.")
            return false
        end
        RDU.LoadRecord(ply)
        local current = RDU.Rank(ply:GetNWInt("rdu_flights"))
        if ply:GetNWInt("rdu_xp") > xp then ply:ChatPrint("+50 опыта за новый маршрут.") end
        if current ~= previous then
            ply:ChatPrint("Повышение по службе! Новое звание — " .. current.name .. ".")
        else
            ply:ChatPrint("Вылет засчитан. Всего в личном деле — " .. ply:GetNWInt("rdu_flights"))
        end
        return true
    end

    function GM:ShowTeam(ply)
        ply:ConCommand("rdu_record")
    end
    return
end

local window
local function openRecord()
    if IsValid(window) then window:Remove() end
    local ply = LocalPlayer()
    local registered = ply:GetNWInt("rdu_serial") > 0
    window = vgui.Create("DFrame")
    window:SetSize(math.min(580, ScrW()-16), math.min(456, ScrH()-16))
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
        local current, upcoming = RDU.Rank(flights)
        label(RDU.Identity(ply), true)
        label(current.name .. "    /    Вылетов в зачёте: " .. flights)
        if upcoming then
            label("Следующее звание: " .. upcoming.name .. "   ·   Осталось: " .. (upcoming.flights - flights))
        else
            label("Достигнуто высшее звание гарнизона.")
        end
        for _, rank in ipairs(RDU.Ranks) do
            local mark = rank == current and "   ◀" or ""
            label(rank.flights .. "   /   " .. rank.name .. mark)
        end
        label("В зачёт идут успешные вылеты с вашим участием.")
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
