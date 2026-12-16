-- One unit, shared assignments and optional player-led platoons.
local home = "Основной"
local standard = {walk = 156, run = 226, burden = 0.90}
local specialties = {
    {name = "Мобильность", walk = 156, run = 246, burden = 0.80},
    {name = "Снабжение", walk = 156, run = 214, burden = 1}
}

if SERVER then
    local groups = {}
    local function assign(ply, name)
        local group = groups[name]
        ply:SetNWString("rdu_platoon", name)
        ply:SetNWInt("rdu_specialty", group and group.specialty or 0)
        ply:SetNWBool("rdu_leader", group and group.leader == ply or false)
    end

    local function leave(ply)
        RDU.LeaveSupply(ply)
        local name = ply:GetNWString("rdu_platoon", home)
        local group = groups[name]
        assign(ply, home)
        if not group then return end
        group.members[ply] = nil
        if group.leader ~= ply then return end
        group.leader = next(group.members)
        if group.leader then
            assign(group.leader, name)
        else
            groups[name] = nil
        end
    end

    hook.Add("PlayerInitialSpawn", "RDU_Enroll", function(ply) assign(ply, home) end)
    hook.Add("PlayerDisconnected", "RDU_Leave", leave)

    concommand.Add("rdu_platoon", function(ply, _, args)
        if not IsValid(ply) then return end
        if GetGlobalString("rdu_phase") == "active" then
            ply:ChatPrint("Сменить взвод можно после вылета.")
            return
        end
        local action, name = args[1], args[2]
        if action == "leave" then
            leave(ply)
            return
        end
        if not name or not name:match("^[a-zA-Z0-9]+$") or #name > 10 then
            ply:ChatPrint("Позывной взвода — от 1 до 10 латинских букв или цифр.")
            return
        end
        name = name:upper()
        local group = groups[name]
        if action == "create" then
            local specialty = tonumber(args[3])
            if not specialties[specialty] then return end
            if group then
                ply:ChatPrint("Позывной занят. Выберите другой или вступите в этот взвод.")
                return
            end
            leave(ply)
            group = {leader = ply, members = {}, specialty = specialty}
            groups[name] = group
        elseif action == "join" then
            if not group then
                ply:ChatPrint("Взвод с таким позывным не найден.")
                return
            end
            if group.members[ply] then return end
            leave(ply)
        else
            return
        end
        group.members[ply] = true
        assign(ply, name)
        ply:ChatPrint("Взвод " .. name .. ". Профиль — " .. specialties[group.specialty].name)
    end)

    function GM:ShowHelp(ply)
        ply:ConCommand("rdu_roster")
    end
end

hook.Add("SetupMove", "RDU_PlatoonPace", function(ply, move)
    local profile = specialties[ply:GetNWInt("rdu_specialty")] or standard
    local speed = move:KeyDown(IN_SPEED) and profile.run or profile.walk
    if ply:GetNWBool("rdu_carry") then speed = speed * profile.burden end
    move:SetMaxClientSpeed(speed)
    move:SetMaxSpeed(speed)
end)

if SERVER then return end

local function affiliation(ply)
    local name = ply:GetNWString("rdu_platoon", home)
    local profile = specialties[ply:GetNWInt("rdu_specialty")]
    return name .. (profile and " / " .. profile.name or "")
end

hook.Add("HUDPaint", "RDU_Unit", function()
    local ply = LocalPlayer()
    if not IsValid(ply) then return end
    draw.SimpleTextOutlined("F1   Взвод · " .. affiliation(ply), "RDU_Text", 26, ScrH() - 34,
        Color(146,225,232), TEXT_ALIGN_LEFT, TEXT_ALIGN_CENTER, 2, Color(8,16,24))
end)

local roster
concommand.Add("rdu_roster", function()
    if IsValid(roster) then roster:Close() return end
    roster = vgui.Create("DFrame")
    roster:SetSize(math.min(740, ScrW()-24), math.min(488, ScrH()-24))
    roster:Center()
    roster:SetTitle("Гарнизон  •  Взводы")
    roster:MakePopup()
    local list = vgui.Create("DListView", roster)
    list:Dock(FILL)
    list:AddColumn("Личный номер и позывной")
    list:AddColumn("Звание"):SetFixedWidth(165)
    list:AddColumn("Взвод и профиль")
    list:AddColumn("Роль"):SetFixedWidth(96)
    local footer = vgui.Create("DPanel", roster)
    footer:Dock(BOTTOM)
    local viewer = LocalPlayer()
    local canReview = viewer:IsSuperAdmin() or viewer:GetNWBool("rdu_officer")
    footer:SetTall(canReview and 221 or 194)
    footer:SetPaintBackground(false)
    local function row(class, text)
        local item = vgui.Create(class, footer)
        item:Dock(TOP)
        item:DockMargin(2,3,2,0)
        item:SetTall(24)
        item:SetText(text)
        return item
    end
    local function send(...)
        RunConsoleCommand("rdu_platoon", ...)
        roster:Close()
    end
    row("DLabel", "Укажи позывной взвода или выбери бойца из списка.")
    local name = row("DTextEntry", "")
    name:SetPlaceholderText("Например, ORBIT")
    local review
    if canReview then
        review = row("DButton", "Выберите кандидата с отметкой «Аттестация»")
        review:SetEnabled(false)
    end
    for _, member in ipairs(player.GetHumans()) do
        local rank, _, grade = RDU.ServiceRank(member)
        local eligible = canReview and member ~= viewer and RDU.ReviewDue(member)
        local title = rank.name .. (eligible and " · Аттестация" or "")
        local line = list:AddLine(RDU.Identity(member), member:GetNWInt("rdu_serial") > 0 and title or "—", affiliation(member),
            member:GetNWBool("rdu_leader") and "Командир" or "Боец")
        if eligible then
            line.candidate = member
            line.nextGrade = grade + 1
            line.flights = member:GetNWInt("rdu_flights")
        end
        line.platoon = member:GetNWString("rdu_platoon", home)
    end
    function list:OnRowSelected(_, line)
        name:SetText(line.platoon == home and "" or line.platoon)
        if not review then return end
        local candidate = line.candidate
        review:SetEnabled(IsValid(candidate))
        if not IsValid(candidate) then
            review:SetText("Выберите кандидата с отметкой «Аттестация»")
            return
        end
        local serial = tostring(candidate:GetNWInt("rdu_serial"))
        local nextRank = RDU.Ranks[line.nextGrade].name
        review:SetText("Аттестация • " .. RDU.Identity(candidate) .. " • " .. nextRank)
        local function decide(action)
            RunConsoleCommand("rdu_review", serial, tostring(line.nextGrade), tostring(line.flights), action)
            if IsValid(roster) then roster:Close() end
        end
        review.DoClick = function()
            if not IsValid(candidate) then return end
            Derma_Query(RDU.Identity(candidate) .. " • Вылетов: " .. line.flights ..
                "\nСледующее звание: " .. nextRank .. "\nПри отсрочке нужен ещё один успешный вылет.",
                "Офицерская аттестация",
                "Повысить", function() decide("approve") end,
                "Отложить", function() decide("defer") end,
                "Отмена", function() end)
        end
    end
    row("DButton", "Вступить по позывному").DoClick = function() send("join", name:GetValue()) end
    row("DButton", "Создать · Мобильность · быстрее бег без груза, медленнее с ящиком").DoClick =
        function() send("create", name:GetValue(), "1") end
    row("DButton", "Создать · Снабжение · одинаковый темп с грузом и без него").DoClick =
        function() send("create", name:GetValue(), "2") end
    row("DButton", "Вернуться в основной взвод").DoClick = function() send("leave") end
    row("DLabel", "Состав действует до выхода последнего участника. Смена между вылетами.")
end)
