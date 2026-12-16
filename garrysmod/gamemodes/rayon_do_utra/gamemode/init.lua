AddCSLuaFile("base.lua")
AddCSLuaFile("field.lua")
AddCSLuaFile("careers.lua")
AddCSLuaFile("shop.lua")
AddCSLuaFile("bank.lua")
AddCSLuaFile("supply.lua")
AddCSLuaFile("garrison.lua")
AddCSLuaFile("operations.lua")
AddCSLuaFile("service.lua")
AddCSLuaFile("platoons.lua")
AddCSLuaFile("cl_init.lua")
AddCSLuaFile("shared.lua")
include("shared.lua")
include("service.lua")
include("garrison.lua")
include("operations.lua")
include("supply.lua")
include("platoons.lua")
include("field.lua")
include("base.lua")
local Round = include("round.lua")

local points = RDU.points
local scene, actions, crates, beacons = {}, {}, {}, {}
local round, origin, platform, travelStart, travelDuration
local nextUpdate = 0
local nextHeartbeat = 0
local participants = {}
local helper, soloRole, helperStep
local helperTasks = {}
local drone, droneTarget, nextVisit
local colors = {
    white = Color(217, 228, 232),
    amber = Color(255, 155, 59),
    cyan = Color(79, 222, 242),
    blue = Color(45, 67, 84),
    red = Color(137, 64, 51)
}
local models = {
    plate = "models/hunter/plates/plate2x3.mdl",
    box = "models/props_junk/wood_crate001a.mdl",
    terminal = "models/props_c17/consolebox01a.mdl",
    beacon = "models/props_c17/oildrum001.mdl"
}
local names = {
    off = "Ожидает подключения",
    platform = "Платформа",
    corridor = "Коридор"
}

local function message(ply, value)
    if IsValid(ply) then ply:ChatPrint(value) end
end

local function announce(value)
    PrintMessage(HUD_PRINTTALK, "[Последний вылет] " .. value)
end

local function contribute(ply)
    if ply:IsPlayer() and not ply:IsBot() then RDU.MarkContribution(participants, ply) end
end

local function rewardContributors()
    RDU.ResolveFlight(round.route, true)
    RDU.RewardTeam(participants, round.route)
    participants = {}
end

local function publish()
    SetGlobalString("rdu_phase", round.phase)
    SetGlobalString("rdu_solo_role", soloRole or "")
    SetGlobalString("rdu_route", round.route)
    SetGlobalString("rdu_selected", round.selected)
    SetGlobalFloat("rdu_deadline", round.deadline or 0)
    SetGlobalInt("rdu_delivered", round.delivered)
    SetGlobalBool("rdu_in_transit", round.inTransit == true)
end

local function surfaceAt(x, y)
    return util.TraceLine({
        start = Vector(x, y, 4096),
        endpos = Vector(x, y, -16380),
        mask = MASK_SOLID_BRUSHONLY
    })
end

local function findOrigin()
    for _, center in ipairs({Vector(2048, 2048, 0), Vector(-2048, 2048, 0), Vector(2048, -2048, 0)}) do
        local floor = surfaceAt(center.x, center.y)
        if floor.HitWorld and floor.HitNormal.z > 0.98 then
            local usable = true
            for _, offset in pairs(points) do
                local sample = surfaceAt(center.x + offset.x, center.y + offset.y)
                if not sample.HitWorld or math.abs(sample.HitPos.z - floor.HitPos.z) > 4 then
                    usable = false
                    break
                end
            end
            if usable then return floor.HitPos + Vector(0, 0, 2) end
        end
    end
end

local function prop(model, offset, label, tint, action)
    local ent = ents.Create("prop_dynamic_override")
    if not IsValid(ent) then error("RDU: could not create prop_dynamic_override") end
    ent:SetModel(util.IsValidModel(model) and model or models.box)
    ent:SetPos(origin + offset)
    ent:Spawn()
    ent:SetMoveType(MOVETYPE_NONE)
    ent:SetSolid(SOLID_NONE)
    ent:SetColor(tint)
    ent:SetNWBool("rdu_scene", true)
    if label then ent:SetNWString("rdu_label", label) end
    if action then
        ent:SetNWString("rdu_action", action)
        actions[#actions + 1] = ent
    end
    scene[#scene + 1] = ent
    return ent
end

local function cargoHome(id)
    return points.warehouse + Vector(-37, (id == 1 and -40 or 40), 20)
end

local function cargoOnPlatform(id)
    return Vector(0, (id == 1 and -27 or 27), 24)
end

local function tintBeacons(active)
    for _, ent in ipairs(beacons) do ent:SetColor(active and colors.amber or colors.blue) end
end

local function setCargoLabel(id, label, action, tint)
    local ent = crates[id]
    ent:SetNWString("rdu_label", label)
    ent:SetNWString("rdu_action", action)
    ent:SetColor(tint or colors.white)
end

local function putGround(id, pos)
    crates[id]:SetPos(pos)
    setCargoLabel(id, "Ящик " .. id, "pick", colors.amber)
end

local function dockPose(id)
    return origin + points.dock + Vector(49, (id == 1 and -32 or 32), 28)
end

local function resetScene()
    for _, ent in ipairs(scene) do if IsValid(ent) then ent:Remove() end end
    scene, actions, crates, beacons = {}, {}, {}, {}
    drone, droneTarget, nextVisit = nil, nil, nil
    SetGlobalBool("rdu_patrol", false)
    round, travelStart = Round.new(), nil
    participants = {}
    helper, soloRole, helperStep, helperTasks = nil, nil, nil, {}
    prop("models/props_c17/furnituretable001a.mdl", RDU.FieldDesk, "Рейс 17 · Штаб", colors.cyan, "fielddesk")
    local dock = prop(models.plate, points.dock, "Площадка шаттла", colors.cyan, "deliver")
    dock:SetAngles(Angle(0, 90, 0))
    prop(models.plate, points.warehouse, "Склад", colors.blue)
    prop(models.terminal, Vector(-856, 0, 0), "Снабжение · F4", colors.white, "depot")
    RDU.BuildShelves(prop, models, colors)
    prop(models.terminal, points.start, "Терминал вылета", colors.cyan, "start")
    prop(models.terminal, points.power, "Щиток питания", colors.amber, "power")
    prop(models.terminal, points.launch, "Пуск платформы", colors.cyan, "launch")
    platform = prop(models.plate, points.platform + Vector(0, 0, 7),
        "Грузовая платформа", colors.blue, "load")
    platform:SetAngles(Angle(0, 90, 0))

    for _, x in ipairs({-440, -220, 0, 220, 440}) do
        for _, y in ipairs({250, 342}) do
            local beacon = prop(models.beacon, Vector(x, y, 0), nil, colors.blue)
            beacon:SetNWBool("rdu_beacon", true)
            beacons[#beacons + 1] = beacon
        end
    end
    prop(models.plate, points.corridor, "Контрольная точка коридора", colors.blue)
    for id = 1, 2 do
        crates[id] = prop(models.box, cargoHome(id), "Ящик " .. id, colors.amber, "pick")
        crates[id].rduCargo = id
    end
    SetGlobalVector("rdu_origin", origin)
    SetGlobalBool("rdu_scene_ready", true)
    publish()
    for index, ply in ipairs(player.GetAll()) do
        if ply:Alive() then
            if not RDU.InBase(ply:GetPos(),origin) and not RDU.OnField(ply) and GetGlobalString("rdu_job", "") == "" then
                ply:SetPos(origin + points.spawn + Vector(0, 35 * (index - 1), 0))
                ply:SetEyeAngles(Angle(0, 0, 0))
            end
            ply:SetNWBool("rdu_carry", false)
        end
    end
end

function GM:InitPostEntity()
    SetGlobalBool("rdu_scene_ready", false)
    if game.GetMap() ~= RDU.map then
        print("[RDU] Use map " .. RDU.map)
        return
    end
    origin = findOrigin()
    if not origin then
        print("[RDU] Could not find a clear floor on " .. RDU.map)
        return
    end
    RDU.BuildBase(origin)
    resetScene()
    if game.IsDedicated() then file.CreateDir("rdu") end
    print("[RDU] Prototype scene ready")
end

function GM:PlayerSpawn(ply)
    if origin then
        local offset = (ply:EntIndex() % 4) * 32
        ply:SetPos(origin + points.spawn + Vector(0, offset, 0))
        ply:SetEyeAngles(Angle(0, 0, 0))
    end
    ply:SetModel("models/player/group03/male_07.mdl")
    ply:StripWeapons()
    ply:SetWalkSpeed(156)
    ply:SetRunSpeed(226)
    if not ply:IsBot() then
        RDU.LoadRecord(ply)
        RDU.BaseSpawn(ply)
    end
    ply:SetNWBool("rdu_carry", false)
end

function GM:PlayerShouldTakeDamage() return false end
function GM:PlayerNoClip() return false end
function GM:CanPlayerSuicide() return false end

local function patrol(now)
    if not IsValid(drone) or now < nextVisit then return end
    if not droneTarget or round.cargo[droneTarget].location ~= "ground" then
        droneTarget = nil
        for id, box in ipairs(round.cargo) do
            if box.location == "ground" and not box.intercepted then
                droneTarget = id
                break
            end
        end
        if not droneTarget then
            nextVisit = now + 1
            return
        end
    end
    local goal = crates[droneTarget]:GetPos() + Vector(0, 0, 41)
    local delta = goal - drone:GetPos()
    if delta:LengthSqr() > 10 ^ 2 then
        drone:SetPos(drone:GetPos() + delta:GetNormalized() * 5)
        return
    end

    local id = droneTarget
    round.cargo[id].cleared = false
    round.cargo[id].intercepted = true
    putGround(id, origin + points.warehouse + Vector(-160, id == 1 and -148 or 148, 21))
    announce("Дрон перенёс ящик " .. id .. " за склад. Заберите его по метке.")
    droneTarget = nil
    nextVisit = now + 20
    drone:SetPos(origin + Vector(100, -400, 64))
end

local function startRound()
    if round:Start(CurTime(), RDU.duration) then
        if not soloRole and player.GetHumans()[2] then
            drone = prop("models/combine_scanner.mdl", Vector(100, -400, 64),
                "Дрон перехвата", colors.red, "drone")
            nextVisit = CurTime() + 8
            SetGlobalBool("rdu_patrol", true)
            announce("Дрон ищет свободный груз. Подойдите и нажмите E, чтобы отвлечь его на " .. RDU.DistractionTime() .. " с.")
        end
        publish()
        announce("Вылет через 10 минут. Доставьте на площадку оба ящика со склада.")
    end
end

local function timeout(now)
    if round.phase ~= "active" or now < round.deadline then return end
    round:Tick(now)
    RDU.ResolveFlight(round.route, false)
    announce("Окно вылета закрыто. Перезапуск через терминал у шаттла.")
    publish()
end

local function dropCargo(ply, returnHome)
    if not round then return end
    local id = round:Drop(ply)
    if not id then return end
    ply:SetNWBool("rdu_carry", false)
    local pos = origin + cargoHome(id)
    if not returnHome then
        local ahead = ply:GetPos() + ply:GetForward() * 42
        local floor = surfaceAt(ahead.x, ahead.y)
        if floor.HitWorld and math.abs(floor.HitPos.z - origin.z) < 12 then
            pos = floor.HitPos + Vector(0, 0, 21)
        end
    else
        round.cargo[id].cleared = false
    end
    putGround(id, pos)
end

hook.Add("PlayerDisconnected", "RDU_ReturnCargo", function(ply)
    dropCargo(ply, true)
    if not round or round.phase ~= "active" then return end
    for _, other in ipairs(player.GetHumans()) do
        if other ~= ply then return end
    end
    resetScene()
end)

hook.Add("PlayerDeath", "RDU_DropCargo", function(ply)
    dropCargo(ply, true)
end)

local function useTerminal(ply)
    if round.phase == "won" or round.phase == "lost" then
        resetScene()
        announce("Площадка готова к повторному вылету.")
    elseif round.phase == "idle" then
        if player.GetHumans()[2] then
            startRound()
            return
        end
        soloRole = ply:KeyDown(IN_WALK) and "power" or "cargo"
        local offset = soloRole == "power" and points.warehouse + Vector(58, 88, 0)
            or points.power + Vector(-38, -88, 0)
        helper = prop("models/humans/group03/male_07.mdl", offset, "Напарник Миро", colors.white)
        if soloRole == "cargo" then
            prop(models.terminal, points.radio, "Связь с помощником", colors.cyan, "radio")
        end
        startRound()
        if soloRole == "power" then
            announce("Миро: Выбери линию у щитка клавишей E, затем подай питание через Alt + E. Груз беру я.")
        else
            announce("Миро: Бери по ящику со склада. У терминала «Связь с помощником» выбери линию и дай мне команду.")
        end
    end
end

local function dispatch()
    if not round:Dispatch() then return false end
    travelDuration = RDU.PlatformTime()
    travelStart = CurTime()
    sound.Play("buttons/button9.wav", origin + points.launch, 84)
    announce("Платформа в пути. До прибытия " .. travelDuration .. " с.")
    return true
end

local function deliver(carrier)
    local id = round:Deliver(carrier)
    if not id then return false end
    contribute(carrier)
    if round.phase == "won" then rewardContributors() end
    if carrier:IsPlayer() then carrier:SetNWBool("rdu_carry", false) end
    crates[id]:SetPos(dockPose(id))
    setCargoLabel(id, "", "", colors.cyan)
    announce(round.phase == "won" and "Груз принят. Шаттл готов к вылету!" or "Принят первый ящик.")
    return true
end

local function load(carrier)
    local id = round:Load(carrier)
    if not id then return false end
    contribute(carrier)
    if carrier:IsPlayer() then carrier:SetNWBool("rdu_carry", false) end
    crates[id]:SetPos(platform:GetPos() + cargoOnPlatform(id))
    setCargoLabel(id, "", "", colors.amber)
    return true
end

local function queueHelper(point, done)
    helperTasks[#helperTasks + 1] = {position = point, done = done}
end

local function sendHelperForCargo()
    for id, cargo in ipairs(round.cargo) do
        if cargo.location == "ground" then
            local box = crates[id]
            local pickup = box:GetPos()
            queueHelper(Vector(pickup.x, pickup.y, origin.z), function()
                if round:Pick(id, helper) then setCargoLabel(id, "", "", colors.amber) end
            end)
            if round.route == "platform" then
                queueHelper(origin + points.platform, function() load(helper) end)
            else
                queueHelper(origin + points.corridor, function() round:Cross(helper) end)
                queueHelper(origin + points.dock, function() deliver(helper) end)
            end
        end
    end
    if round.route == "platform" then
        queueHelper(origin + points.launch, function() dispatch() end)
    end
end

local function helperThink(now)
    if not IsValid(helper) then return end
    if not helperStep then
        helperStep = table.remove(helperTasks, 1)
        if not helperStep then return end
        helperStep.start = now
        helperStep.from = helper:GetPos()
        local delta = helperStep.position - helperStep.from
        helperStep.duration = math.max(delta:Length() / 175, 0.2)
        helper:SetAngles(Angle(0, math.deg(math.atan2(delta.y, delta.x)), 0))
        local walk = helper:LookupSequence("walk_all")
        if walk >= 0 then helper:ResetSequence(walk) end
    end
    local step = helperStep
    local progress = math.Clamp((now - step.start) / step.duration, 0, 1)
    helper:SetPos(LerpVector(progress, step.from, step.position))
    if progress == 1 then
        helperStep = nil
        local idle = helper:LookupSequence("idle_all_01")
        if idle >= 0 then helper:ResetSequence(idle) end
        if step.done then step.done() end
        publish()
    end
end

local function usePower(ply)
    if ply:KeyDown(IN_WALK) then
        if round:CommitPower() then
            contribute(ply)
            local corridor = round.route == "corridor"
            tintBeacons(corridor)
            if corridor then
                for _, id in ipairs(round:Unload()) do
                    putGround(id, origin + points.platform + Vector(-75, (id == 1 and -30 or 30), 21))
                end
            end
            sound.Play("buttons/button3.wav", origin + points.power, 83)
            announce("Питание подано. Линия — " .. names[round.route] .. ".")
            if soloRole == "power" then
                announce("Миро: Принял. Забираю груз. Встретимся у шаттла.")
                sendHelperForCargo()
            elseif soloRole == "cargo" then
                local advice = corridor and "Неси ящики через центральные фонари. Сдавай их у синей площадки."
                    or "Поставь оба ящика на платформу и нажми «Пуск платформы»."
                announce("Миро: " .. advice)
            end
        else
            message(ply, "Заряд уже подан на линию «" .. names[round.route] .. "».")
        end
    elseif round:CyclePower() then
        message(ply, "Выбрана линия «" .. names[round.selected] .. "». Alt + E подаст заряд.")
    else
        message(ply, "Заряд уже подан на линию «" .. names[round.route] .. "».")
    end
end

function GM:KeyPress(ply, key)
    if not round or not ply:Alive() or (key ~= IN_USE and key ~= IN_RELOAD) then return end
    if not ply:IsBot() and ply:GetNWInt("rdu_serial") == 0 then
        message(ply, "Сначала зарегистрируйтесь. Откройте личное дело по F2 или командой rdu_record.")
        return
    end
    timeout(CurTime())
    if key == IN_RELOAD then
        dropCargo(ply, false)
        return
    end

    if RDU.UseBase(ply, CurTime()) then return end
    if RDU.UseField(ply, CurTime()) or RDU.UseDuty(ply, CurTime()) then return end
    local target = RDU.FindTarget(ply:EyePos(), ply:GetAimVector(), actions)
    if not IsValid(target) then return end
    local action = target:GetNWString("rdu_action")
    if action == "fielddesk" then return RDU.FieldOrder(ply, origin, CurTime()) end
    if action == "depot" then return RDU.UseDepot(ply) end
    if action == "start" then
        useTerminal(ply)
        return
    end
    if round.phase ~= "active" then return end

    if action == "drone" then
        if CurTime() >= nextVisit then contribute(ply) end
        droneTarget = nil
        local pause = RDU.DistractionTime()
        nextVisit = CurTime() + pause
        drone:SetPos(origin + Vector(100, -400, 64))
        message(ply, "Дрон отступил на " .. pause .. " с.")
    elseif action == "power" or (action == "radio" and soloRole == "cargo" and IsValid(helper)) then
        usePower(ply)
    elseif action == "pick" and ply:GetNWBool("rdu_rescue") then
        message(ply, "Сначала сдайте груз дежурства, чтобы взять ящик.")
    elseif action == "pick" and round:Pick(target.rduCargo, ply) then
        round.cargo[target.rduCargo].intercepted = false
        ply:SetNWBool("rdu_carry", true)
        setCargoLabel(target.rduCargo, "", "", colors.amber)
    elseif action == "load" then
        if load(ply) then
            message(ply, "Ящик на платформе.")
        elseif round.route == "corridor" then
            message(ply, "Коридор запитан. Отнеси ящик через его контрольную точку.")
        else
            message(ply, "Поднеси сюда ящик со склада.")
        end
    elseif action == "launch" then
        if dispatch() then
            contribute(ply)
        else
            message(ply, "Нужны два ящика на платформе и питание линии «Платформа».")
        end
    elseif action == "deliver" and not deliver(ply) then
        message(ply, "Для ручной доставки пройди с ящиком между центральными фонарями коридора.")
    end
    publish()
end

function GM:Think()
    if not round then return end
    local now = CurTime()
    if now < nextUpdate then return end
    nextUpdate = now + 0.035
    if game.IsDedicated() and now >= nextHeartbeat then
        nextHeartbeat = now + 15
        file.Write("rdu/heartbeat.txt", string.format("players=%d phase=%s\n", player.GetCount(), round.phase))
    end
    RDU.BaseThink(now)
    RDU.FieldThink(now)
    RDU.DutyThink(now, origin)
    timeout(now)
    if round.phase ~= "active" then return end
    helperThink(now)
    patrol(now)

    if travelStart then
        local progress = math.Clamp((now - travelStart) / travelDuration, 0, 1)
        platform:SetPos(origin + LerpVector(progress, points.platform, points.platformEnd) + Vector(0, 0, 7))
        for id, ent in ipairs(crates) do ent:SetPos(platform:GetPos() + cargoOnPlatform(id)) end
        if progress == 1 and round:Arrive() then
            rewardContributors()
            travelStart = nil
            for id, ent in ipairs(crates) do ent:SetPos(dockPose(id)) end
            announce("Груз принят. Шаттл готов к вылету!")
            publish()
        end
        return
    end

    for id, cargo in ipairs(round.cargo) do
        local ply = cargo.carrier
        if IsValid(ply) then
            crates[id]:SetPos(ply:GetPos() + ply:GetForward() * 47 + Vector(0, 0, 36))
            local fromGate = ply:GetPos() - (origin + points.corridor)
            if math.abs(fromGate.x) <= 64 and math.abs(fromGate.y) <= 49 and math.abs(fromGate.z) <= 68 then
                if round.route == "corridor" and not cargo.cleared then
                    if ply:IsPlayer() then
                        message(ply, "Отметка коридора получена. Неси ящик на площадку шаттла.")
                    end
                    round:Cross(ply)
                end
            end
        end
    end
end

concommand.Add("rdu_start", function(ply)
    if round and (not IsValid(ply) or ply:IsAdmin()) then startRound() end
end)

concommand.Add("rdu_reset", function(ply)
    if origin and (not IsValid(ply) or ply:IsAdmin()) then resetScene() end
end)
