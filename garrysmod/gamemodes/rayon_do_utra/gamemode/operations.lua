-- The duty rotation has its own clock and entities. Restarting a flight cannot
-- erase an assignment in progress.
local jobs = {
    supply = {
        name = "Срочная поставка",
        hint = "Подберите контейнер по E и сдайте в пункте приёма по E.",
        detail = "При нулевом остатке перенесите всю партию в пункт приёма. Если дефицит остался, задание повторится. За неполную партию ресурсы не начисляются.",
        seconds = 150
    },
    repair = {
        name = "Ручной запуск",
        hint = "Запустите аварийные пульты по порядку клавишей E.",
        detail = "При аварии следуйте от пульта к пульту. После запуска последнего система вернётся в норму. При провале расходуется один доступный резерв.",
        seconds = 90
    },
    survey = {
        name = "Обзор сектора",
        hint = "Оставайтесь у каждого маяка 8 секунд для калибровки.",
        detail = "Открывается при трёх резервах. Сопровождайте сканер по маякам. Если все отойдут, калибровка остановится. При провале расходуется резерв разведки.",
        seconds = 120
    },
    escort = {
        name = "Тихий ход",
        hint = "Сопровождайте дрона. На остановках нажимайте E.",
        detail = "Дрон движется, пока кто-то рядом. Ведите его по маршруту и снимайте блокировку на каждой остановке.",
        seconds = 150
    },
    relay = {
        name = "Помехи в эфире",
        hint = "Включите узлы. Отгоняйте дрона помех клавишей E.",
        detail = "Включите все узлы одновременно. Дрон отключает работающие узлы. Подойдите к нему и нажмите E, чтобы выиграть 15 секунд.",
        seconds = 120
    },
    rescue = {
        name = "Потерянный сигнал",
        hint = "Подберите разведчика по E и отнесите его к станции.",
        detail = "Каждый может нести одного разведчика. Заберите его по E, затем нажмите E у станции. При выходе из игры разведчик вернётся в сектор.",
        seconds = 135
    }
}
local commands = {
    collect = "Взять контейнер",
    deposit = "Сдать в пункт приёма",
    restore = "Запустить пульт",
    reboot = "Перезапустить дрона",
    connect = "Включить ретранслятор",
    jam = "Отвлечь дрона помех",
    rescue = "Подобрать разведчика",
    returnbot = "Сдать разведчика"
}

if CLIENT then
    RDU.JobPrompts = commands
    local function status()
        local job = jobs[GetGlobalString("rdu_job")]
        local left = math.max(0, math.ceil(GetGlobalFloat("rdu_job_time") - CurTime()))
        if not job then
            if GetGlobalFloat("rdu_job_time") == 0 then return "Ожидаем регистрацию", "" end
            return "Следующее задание через " .. left .. " с", RDU.BaseSummary()
        end
        local progress = GetGlobalInt("rdu_done") .. "/" .. GetGlobalInt("rdu_goal")
        local hint = job.hint
        if job == jobs.repair then
            local system = RDU.SystemName(GetGlobalString("rdu_fault"))
            hint = (system or "Авария") .. " · Пульты по порядку, клавиша E."
        elseif job == jobs.survey then
            hint = "Стойте рядом с маяком · Калибровка " .. GetGlobalInt("rdu_scan") .. " / 8 с"
        end
        if LocalPlayer():GetNWBool("rdu_rescue") then
            hint = job == jobs.supply and "Сдайте контейнер в пункт приёма по E." or "Верните разведчика на станцию по E."
        end
        return string.format("%s    %s    %02d:%02d", job.name, progress, math.floor(left/60), left%60), hint
    end

    local function direction()
        local ply = LocalPlayer()
        local delta = GetGlobalVector("rdu_job_point") - ply:GetPos()
        local angle = math.AngleDifference(delta:Angle().y, ply:EyeAngles().y)
        if math.abs(angle) > 140 then return "позади" end
        if angle > 35 then return "слева" end
        if angle < -35 then return "справа" end
        return "впереди"
    end

    hook.Add("HUDPaint", "RDU_Duty", function()
        if not GetGlobalBool("rdu_scene_ready") or not IsValid(LocalPlayer()) then return end
        local title, hint = status()
        if jobs[GetGlobalString("rdu_job")] then
            local key = GetGlobalString("rdu_job")
            local target = key == "supply" and "Пункт приёма" or key == "rescue" and "Станция" or "Цель"
            title = title .. "    ·    " .. target .. " " .. direction()
        end
        surface.SetFont("RDU_Text")
        local width = math.max(surface.GetTextSize(title) + 100, surface.GetTextSize(hint) + 36)
        draw.RoundedBox(3, 25, 138, width, hint == "" and 35 or 61, Color(8,16,24,235))
        draw.SimpleText("F3   " .. title, "RDU_Text", 42, 144, Color(255,190,101))
        draw.SimpleText(hint, "RDU_Text", 42, 170, Color(221,235,241))
    end)

    local board
    concommand.Add("rdu_jobs", function()
        if IsValid(board) then board:Close() return end
        board = vgui.Create("DFrame")
        board:SetSize(math.min(600, ScrW()-20), math.min(475, ScrH()-20))
        board:Center()
        board:SetTitle("Дежурство гарнизона")
        board:MakePopup()
        local scroll = vgui.Create("DScrollPanel", board)
        scroll:Dock(FILL)
        local function line(text, heading)
            local label = scroll:Add("DLabel")
            label:Dock(TOP)
            label:DockMargin(14, heading and 12 or 4, 14, 0)
            label:SetFont("RDU_Text")
            label:SetTextColor(heading and Color(255,194,118) or color_white)
            label:SetWrap(true)
            label:SetAutoStretchVertical(true)
            label:SetText(text)
            return label
        end
        local current = line("", true)
        local hint = line("", false)
        local stock = line("", true)
        local cost = line("", false)
        local systems = line("", true)
        local effects = line("", false)
        local change = line("", false)
        local priority = line("", true)
        local last
        local think = board.Think
        board.Think = function(self)
            think(self)
            local title, instruction = status()
            local total = LocalPlayer():GetNWInt("rdu_jobs_won")
            local header = title .. "    •    Завершено: " .. total
            local summary = RDU.BaseSummary()
            local note = GetGlobalString("rdu_base_note")
            local inventory = RDU.StockSummary()
            local display = header .. instruction .. summary .. note .. inventory
            if last == display then return end
            last = display
            stock:SetText(inventory)
            cost:SetText(RDU.DutyCost(GetGlobalString("rdu_job")))
            systems:SetText(summary)
            effects:SetText(RDU.BaseEffects())
            change:SetText(note)
            priority:SetText(RDU.Priority())
            current:SetText(header)
            hint:SetText(instruction ~= "" and instruction or "Сервер сам объявит следующее задание.")
        end
        line("Как повлиять на базу", true)
        line("Платформа даёт до 3 энергоячеек и резерв энергии, коридор — до 3 запчастей и резерв разведки. Доставка даёт резерв только исправной системе. Срыв вылета расходует запас энергии.", false)
        line("Без ячеек платформа едет на 3 с дольше. Без запчастей отвлечение дрона короче на 5 с.", false)
        line("Сопровождение питает платформу, узлы ускоряют выдачу заданий, разведчики помогают отвлечь дрона перехвата. Победа улучшает систему, тайм-аут ухудшает.", false)
        for _, key in ipairs({"escort","relay","rescue","repair","survey","supply"}) do
            line(jobs[key].name, true)
            line(RDU.DutyCost(key) .. " " .. jobs[key].detail, false)
        end
        line("За вклад в успешное задание — 25 опыта и один зачётный вылет.", true)
    end)
    return
end

local event
local nextStart, nextTick = 0, 0
local scanner = "models/combine_scanner.mdl"
local alert, ready = Color(255,158,57), Color(73,223,237)

function GM:ShowSpare1(ply)
    ply:ConCommand("rdu_jobs")
end

local function mark(ent, name, action)
    ent:SetNWString("rdu_label", name)
    ent:SetNWString("rdu_action", action or "")
    ent:SetColor(action and alert or ready)
end

local function spawn(model, pos, name, action)
    local ent = ents.Create("prop_dynamic_override")
    if not IsValid(ent) then return end
    event.objects[#event.objects+1] = ent
    ent:SetModel(model)
    ent:SetPos(pos)
    ent:Spawn()
    ent:SetMoveType(MOVETYPE_NONE)
    ent:SetSolid(SOLID_NONE)
    ent:SetNWBool("rdu_scene", true)
    ent:SetNWBool("rdu_job_marker", true)
    mark(ent, name, action)
    return ent
end

local function notify(text)
    PrintMessage(HUD_PRINTTALK, "[Гарнизон] " .. text)
end

local function schedule(at)
    nextStart = at
    SetGlobalFloat("rdu_job_time", at)
    SetGlobalString("rdu_job", "")
    SetGlobalInt("rdu_done", 0)
    SetGlobalInt("rdu_goal", 0)
    SetGlobalInt("rdu_scan", 0)
    SetGlobalString("rdu_fault", "")
end

local function finish(now, result)
    local closed = event
    event = nil
    if result == "won" or result == "timeout" then
        RDU.ResolveDuty(closed.key, closed.focus, result == "won")
    end
    schedule(result == "empty" and 0 or now + RDU.DutyDelay())
    for _, ent in ipairs(closed.objects) do
        if IsValid(ent) then ent:Remove() end
    end
    for ply in pairs(closed.carrying) do
        if IsValid(ply) then ply:SetNWBool("rdu_rescue", false) end
    end
    if result == "empty" then return end
    local won = result == "won"
    notify(jobs[closed.key].name .. (won and " — выполнено!" or " — задание завершено без награды."))
    if won then
        for _, ply in ipairs(player.GetHumans()) do
            if closed.participants[ply:SteamID64()] then RDU.CreditFlight(ply, "duty") end
        end
    end
end

local function guide(e)
    local point
    if e.key == "repair" or e.key == "survey" then
        point = e.points[e.done+1]
    elseif e.key == "escort" then
        point = e.bot:GetPos()
    elseif e.key == "rescue" or e.key == "supply" then
        point = e.station:GetPos()
    else
        for _, node in ipairs(e.nodes) do
            if not node.online then
                point = node:GetPos()
                break
            end
        end
    end
    if point then SetGlobalVector("rdu_job_point", point) end
end

local function begin(now, count, origin)
    local key, focus = RDU.NextDuty()
    local goal = math.min(5, count+2)
    local sign = math.random(2) == 1 and 1 or -1
    local points = {}
    for i=0,goal do
        points[i] = origin + Vector(-820 + 1640*i/goal, sign*(i%2 == 0 and 680 or 1120), 0)
    end
    event = {
        key=key, focus=focus, deadline=now+jobs[key].seconds, objects={}, participants={}, carrying={},
        points=points, goal=goal, done=0, resume=now, nodes={}, last=now
    }
    local e = event
    if key == "repair" then
        SetGlobalString("rdu_fault", focus)
        for i = 1, goal do
            local node = spawn("models/props_c17/consolebox01a.mdl", points[i], "")
            if not node then return finish(now, "error") end
            e.nodes[i] = node
        end
        mark(e.nodes[1], "Аварийный пульт 1", "restore")
    elseif key == "survey" then
        e.scan = 0
        e.beacon = spawn("models/props_c17/oildrum001.mdl", points[1], "Маяк 1")
        e.bot = spawn(scanner, points[1]+Vector(0,0,86), "")
    elseif key == "escort" then
        e.bot = spawn(scanner, points[0]+Vector(0,0,54), "Ремонтный дрон")
        e.beacon = spawn("models/props_c17/oildrum001.mdl", points[1], "Остановка 1")
    elseif key == "relay" then
        for i=1,goal do
            local node = spawn("models/props_c17/consolebox01a.mdl", points[i], "Узел " .. i, "connect")
            if not node then return finish(now, "error") end
            node.index = i
            e.nodes[i] = node
        end
        e.bot = spawn(scanner, points[0]+Vector(0,0,55), "Дрон помех")
    else
        local supply = key == "supply"
        e.station = spawn("models/props_c17/consolebox01a.mdl", points[0],
            supply and "Пункт приёма" or "Станция возврата", supply and "deposit" or "returnbot")
        e.pickup = supply and "collect" or "rescue"
        e.label = supply and "Контейнер " or "Разведчик "
        local model = supply and "models/props_junk/wood_crate001a.mdl" or scanner
        for i=1,goal do
            local bot = spawn(model, points[i]+Vector(0,0,supply and 22 or 50), e.label .. i, e.pickup)
            if not bot then return finish(now, "error") end
            bot.index = i
            e.nodes[i] = bot
        end
    end
    local expected = goal + 1
    if key == "escort" or key == "survey" then expected = 2 end
    if key == "repair" then expected = goal end
    if #e.objects ~= expected then return finish(now, "error") end
    guide(e)
    SetGlobalInt("rdu_goal",goal)
    SetGlobalFloat("rdu_job_time",e.deadline)
    SetGlobalString("rdu_job",key)
    notify(jobs[key].name .. ". " .. jobs[key].hint .. " Подробности — F3.")
end

local function credit(ply, now)
    event.participants[ply:SteamID64()] = true
    event.done = event.done+1
    SetGlobalInt("rdu_done",event.done)
    if event.done == event.goal then
        finish(now, "won")
    else
        guide(event)
    end
end

function RDU.UseDuty(ply, now)
    local e = event
    if not e or now >= e.deadline or ply:IsBot() then return false end
    local ent = RDU.FindTarget(ply:EyePos(),ply:GetAimVector(),e.objects)
    if not IsValid(ent) then return false end
    local action = ent:GetNWString("rdu_action")
    if action == "restore" and ent == e.nodes[e.done+1] then
        mark(ent, "")
        credit(ply, now)
        if event then
            local index = e.done + 1
            mark(e.nodes[index], "Аварийный пульт " .. index, "restore")
        end
    elseif action == "reboot" then
        e.waiting = false
        mark(ent,"Ремонтный дрон")
        credit(ply, now)
        if event then
            e.beacon:SetPos(e.points[e.done+1])
            mark(e.beacon,"Остановка " .. (e.done+1))
        end
    elseif action == "connect" then
        ent.online = true
        mark(ent,"Узел " .. ent.index .. " · в сети")
        credit(ply, now)
    elseif action == "jam" then
        if not e.target then
            ply:ChatPrint("Сначала включите узел. Дрона можно отвлечь, когда он летит к цели.")
            return true
        end
        e.participants[ply:SteamID64()] = true
        e.resume = now+15
        e.target = nil
        ent:SetPos(e.points[0]+Vector(0,0,55))
        mark(ent,"Дрон отвлечён")
    elseif action == "collect" or action == "rescue" then
        if e.carrying[ply] or ply:GetNWBool("rdu_carry") then
            ply:ChatPrint("Сначала освободите руки.")
            return true
        end
        e.carrying[ply] = ent
        ent.carrier = ply
        ply:SetNWBool("rdu_rescue",true)
        mark(ent,"")
    elseif action == "deposit" or action == "returnbot" then
        local bot = e.carrying[ply]
        if not IsValid(bot) then
            ply:ChatPrint(e.key == "supply" and "Сначала возьмите контейнер." or "Сначала подберите разведчика.")
            return true
        end
        e.carrying[ply] = nil
        ply:SetNWBool("rdu_rescue",false)
        bot.carrier, bot.safe = nil,true
        bot:SetPos(e.points[0]+Vector(0,bot.index*46,32))
        credit(ply,now)
    end
    return true
end

local function release(ply)
    if not event or not event.carrying[ply] then return end
    local bot = event.carrying[ply]
    event.carrying[ply] = nil
    if IsValid(ply) then ply:SetNWBool("rdu_rescue",false) end
    if IsValid(bot) then
        bot.carrier = nil
        if event.key == "supply" then bot:SetPos(event.points[bot.index]+Vector(0,0,22)) end
        mark(bot, event.label .. bot.index, event.pickup)
    end
end
hook.Add("PlayerDisconnected","RDU_ReturnScout",function(ply)
    release(ply)
    if not event and nextStart == 0 then return end
    for _, other in ipairs(player.GetHumans()) do
        if other ~= ply and other:GetNWInt("rdu_serial") > 0 then return end
    end
    if event then finish(CurTime(),"empty") else schedule(0) end
end)
hook.Add("PlayerDeath","RDU_ReturnScout",release)

local function approach(bot, point, distance)
    local delta = point - bot:GetPos()
    if delta:LengthSqr() <= distance^2 then
        bot:SetPos(point)
        return true
    end
    bot:SetPos(bot:GetPos()+delta:GetNormalized()*distance)
    return false
end

local function escort(e, players, distance)
    if e.waiting then return end
    local moving = false
    for _, ply in ipairs(players) do
        if ply:Alive() and ply:GetNWInt("rdu_serial")>0 and
            (ply:GetPos()-e.bot:GetPos()):LengthSqr() < 200^2 then
            moving = true
            if not e.startPos then e.startPos = {} end
            local pos = e.startPos[ply]
            if not pos then
                e.startPos[ply] = ply:GetPos()
            elseif (ply:GetPos()-pos):LengthSqr() > 180^2 then
                e.participants[ply:SteamID64()] = true
            end
        end
    end
    if not moving then return end
    if approach(e.bot,e.points[e.done+1]+Vector(0,0,54),distance) then
        e.waiting = true
        mark(e.bot,"Перезапуск · E","reboot")
        mark(e.beacon,"")
    end
end

local function interfere(e, now, distance)
    if now < e.resume then return end
    if not e.target then
        for _, node in ipairs(e.nodes) do
            if node.online then
                e.target = node
                mark(e.bot,"Помехи → узел " .. node.index,"jam")
                break
            end
        end
    end
    if not e.target then return end
    local node = e.target
    if approach(e.bot,node:GetPos()+Vector(0,0,55),distance) then
        node.online = false
        mark(node,"Узел " .. node.index,"connect")
        e.done = e.done-1
        SetGlobalInt("rdu_done",e.done)
        guide(e)
        e.resume = now+8
        e.bot:SetPos(e.points[0]+Vector(0,0,55))
        e.target = nil
        mark(e.bot,"Дрон помех")
    end
end

local function survey(e, players, now, dt)
    local operator
    local point = e.points[e.done+1]
    for _, ply in ipairs(players) do
        if ply:Alive() and ply:GetNWInt("rdu_serial") > 0 and
            (ply:GetPos() - point):LengthSqr() <= 140^2 then
            operator = ply
            e.participants[ply:SteamID64()] = true
        end
    end
    if not operator then return end
    local before = math.floor(e.scan)
    e.scan = e.scan + dt
    if e.scan >= 8 then
        e.scan = 0
        SetGlobalInt("rdu_scan", 0)
        credit(operator, now)
        if event then
            local index = e.done + 1
            e.beacon:SetPos(e.points[index])
            e.bot:SetPos(e.points[index] + Vector(0,0,86))
            mark(e.beacon, "Маяк " .. index)
        end
    elseif math.floor(e.scan) ~= before then
        SetGlobalInt("rdu_scan", math.floor(e.scan))
    end
end

function RDU.DutyThink(now, origin)
    if now < nextTick then return end
    nextTick = now + (event and 0.1 or 1)
    local players = player.GetHumans()
    local count = 0
    for _, ply in ipairs(players) do
        if ply:GetNWInt("rdu_serial") > 0 then count = count+1 end
    end
    if count == 0 then
        if event then finish(now,"empty") elseif nextStart ~= 0 then schedule(0) end
        return
    end
    if not event then
        if nextStart == 0 then schedule(now+20)
        elseif now >= nextStart then begin(now,count,origin) end
        return
    end
    local e = event
    if now >= e.deadline then return finish(now,"timeout") end
    for _, ent in ipairs(e.objects) do
        if not IsValid(ent) then return finish(now,"error") end
    end
    local dt = math.min(0.25,now-e.last)
    e.last = now
    if e.key == "repair" then return end
    if e.key == "survey" then
        survey(e, players, now, dt)
    elseif e.key == "escort" then
        escort(e,players,dt*105)
        if now >= e.resume then
            guide(e)
            e.resume = now + 1
        end
    elseif e.key == "relay" then
        interfere(e,now,dt*68)
    else
        for i,bot in ipairs(e.nodes) do
            if IsValid(bot.carrier) then
                bot:SetPos(bot.carrier:GetPos()+bot.carrier:GetForward()*46+Vector(0,0,40))
            elseif e.key == "rescue" and not bot.safe then
                bot:SetPos(e.points[i]+Vector(math.cos(now+i)*70,math.sin(now+i)*70,52))
            end
        end
    end
end
