include("shared.lua")
include("garrison.lua")
include("operations.lua")
include("field.lua")

local white = Color(237, 243, 246)
local muted = Color(173, 194, 204)
local amber = Color(255, 184, 95)
local cyan = Color(104, 228, 243)
local shadow = Color(8, 16, 24, 235)
local signs, nextScan = {}, 0
local routes = {off = "без питания", platform = "грузовая платформа", corridor = "служебный коридор"}

surface.CreateFont("RDU_Title", {font = "DejaVu Sans", size = 28, weight = 800, extended = true})
surface.CreateFont("RDU_Text", {font = "DejaVu Sans", size = 19, weight = 600, extended = true})

local function binding(command, fallback)
    return string.upper(input.LookupBinding(command) or fallback)
end

local function prompt(action, phase, route)
    local use = binding("+use", "E")
    if RDU.JobPrompts[action] then return use .. "  " .. RDU.JobPrompts[action] end
    if action == "fielddesk" or action == "fieldtool" then return use .. "  " .. RDU.FieldPrompt(action) end
    if action == "depot" then return use .. "  Снабжение · Заявки и выдача (F4)" end
    if action == "start" then
        if phase == "idle" then
            if player.GetHumans()[2] then return use .. "  Начать вылет вдвоём" end
            return use .. "  За груз     " .. binding("+walk", "Alt") .. " + " .. use .. "  За щиток"
        end
        if phase == "won" or phase == "lost" then return use .. "  Повторить вылет" end
        return
    end
    if phase ~= "active" then return end
    if (action == "power" or action == "radio") and route == "off" then
        return use .. "  Выбрать линию     " .. binding("+walk", "Alt") .. " + " .. use .. "  Подать заряд"
    end
    local verbs = {
        power = "Заряд подан",
        radio = "Заряд подан",
        drone = "Отвлечь дрона на " .. RDU.DistractionTime() .. " с",
        pick = "Взять ящик",
        launch = "Запустить платформу",
        load = "Поставить ящик на платформу",
        deliver = "Сдать ящик"
    }
    return ((action == "power" or action == "radio") and "" or use .. "  ") .. verbs[action]
end

local function refreshSigns()
    if CurTime() < nextScan then return end
    nextScan = CurTime() + 0.35
    signs = {}
    for _, ent in ipairs(ents.GetAll()) do
        if ent:GetNWBool("rdu_scene") then signs[#signs + 1] = ent end
    end
end

local function drawSigns(ply, target, route)
    local eye, aim = ply:EyePos(), ply:GetAimVector()
    for _, ent in ipairs(signs) do
        if IsValid(ent) then
            local name = ent:GetNWString("rdu_label")
            if name ~= "" then
                local point = ent:LocalToWorld(Vector(0, 0, ent:OBBMaxs().z + (ent:GetNWBool("rdu_shelf") and 66 or 21)))
                local offset = point - eye
                local duty = ent:GetNWBool("rdu_job_marker")
                if duty or (offset:LengthSqr() < 1500 ^ 2 and aim:Dot(offset) > 0) then
                    local screen = point:ToScreen()
                    if screen.visible then
                        if duty then name = "◆ " .. name end
                        draw.SimpleTextOutlined(name, "RDU_Text", screen.x, screen.y,
                            ent == target and amber or (duty and cyan or white), TEXT_ALIGN_CENTER, TEXT_ALIGN_CENTER, 2, shadow)
                    end
                end
            end
            if route == "corridor" and ent:GetNWBool("rdu_beacon") then
                local light = DynamicLight(ent:EntIndex())
                if light then
                    light.pos = ent:GetPos() + Vector(0, 0, 28)
                    light.r, light.g, light.b = 255, 166, 75
                    light.brightness = 1.5
                    light.Decay = 600
                    light.Size = 150
                    light.DieTime = CurTime() + 0.2
                end
            end
        end
    end
end

local function objective(phase, route)
    if phase == "idle" then return "Осмотрите площадку и начните вылет у терминала." end
    if phase == "won" then return "Оба ящика приняты. Шаттл готов к вылету." end
    if phase == "lost" then return "Окно вылета закрыто. Терминал у площадки перезапустит попытку." end
    if GetGlobalBool("rdu_in_transit") then return "Платформа в пути к площадке шаттла." end
    if GetGlobalBool("rdu_patrol") and route == "off" then
        return "Доставьте оба ящика. Отвлеките дрона или заберите груз раньше него."
    end
    if GetGlobalString("rdu_solo_role") == "power" then
        return route == "off" and "Выберите линию у щитка. Миро заберёт груз." or "Миро везёт груз. Встречайте его у шаттла."
    end
    if route == "corridor" then return "Пронесите каждый ящик через контрольную точку и сдайте у шаттла." end
    return "Доставьте оба ящика со склада. Один заряд питает одну линию."
end

function GM:HUDPaint()
    if game.GetMap() ~= RDU.map or not GetGlobalBool("rdu_scene_ready") then return end
    local ply = LocalPlayer()
    if not IsValid(ply) then return end
    if RDU.BaseHUD(ply) then return end
    refreshSigns()

    local phase = GetGlobalString("rdu_phase", "idle")
    local route = GetGlobalString("rdu_route", "off")
    local target = RDU.FindTarget(ply:EyePos(), ply:GetAimVector(), signs)
    drawSigns(ply, target, route)

    local seconds = math.max(0, math.ceil(GetGlobalFloat("rdu_deadline") - CurTime()))
    local time = phase == "active" and string.format("  %02d:%02d", math.floor(seconds / 60), seconds % 60) or ""
    surface.SetFont("RDU_Text")
    local width = surface.GetTextSize(objective(phase, route))
    draw.RoundedBox(3, 25, 23, math.max(462, width + 36), 109, shadow)
    draw.SimpleText("ПОСЛЕДНИЙ ВЫЛЕТ" .. time, "RDU_Title", 42, 32, white)
    draw.SimpleText(objective(phase, route), "RDU_Text", 42, 69, muted)
    draw.SimpleText("Груз " .. GetGlobalInt("rdu_delivered") .. "/2   ·   " .. routes[route],
        "RDU_Text", 42, 98, route == "off" and amber or cyan)

    local xp = ply:GetNWInt("rdu_xp")
    local level = 1 + math.floor(xp / 100)
    draw.SimpleTextOutlined(string.format("Уровень %d   ·   %d опыта", level, xp), "RDU_Text",
        ScrW() - 26, 29, cyan, TEXT_ALIGN_RIGHT, TEXT_ALIGN_TOP, 2, shadow)

    local record = "F2   Создать персонажа"
    if ply:GetNWInt("rdu_serial") > 0 then
        local rank = RDU.ServiceRank(ply)
        record = "F2   " .. rank.name .. "   " .. RDU.Identity(ply)
    end
    draw.SimpleTextOutlined(record, "RDU_Text", ScrW()-26, ScrH()-34,
        cyan, TEXT_ALIGN_RIGHT, TEXT_ALIGN_CENTER, 2, shadow)

    local x, y = ScrW() / 2, ScrH() / 2
    surface.SetDrawColor(white)
    surface.DrawRect(x - 1, y - 1, 3, 3)
    if IsValid(target) then
        local action = target:GetNWString("rdu_action")
        local hint = prompt(action, phase, route)
        if hint then
            draw.SimpleTextOutlined(hint, "RDU_Text", x, y + 68, amber, TEXT_ALIGN_CENTER, TEXT_ALIGN_CENTER, 2, shadow)
        end
        if (action == "power" or action == "radio") and phase == "active" and route == "off" then
            local selected = routes[GetGlobalString("rdu_selected", "platform")]
            draw.SimpleTextOutlined("Выбрана линия «" .. selected .. "»", "RDU_Text",
                x, y + 96, white, TEXT_ALIGN_CENTER, TEXT_ALIGN_CENTER, 2, shadow)
        end
    end
    if ply:GetNWBool("rdu_carry") then
        draw.SimpleTextOutlined(binding("+reload", "R") .. "  Поставить ящик на землю", "RDU_Text",
            x, ScrH() - 62, white, TEXT_ALIGN_CENTER, TEXT_ALIGN_CENTER, 2, shadow)
    end
end

function GM:RenderScreenspaceEffects()
    local ply = LocalPlayer()
    if not IsValid(ply) or not GetGlobalBool("rdu_scene_ready")
        or ply:GetPos():DistToSqr(GetGlobalVector("rdu_origin")) > 2200 ^ 2 then return end
    local route = GetGlobalString("rdu_route", "off")
    DrawColorModify({
        ["$pp_colour_addr"] = 0,
        ["$pp_colour_addg"] = 0.008,
        ["$pp_colour_addb"] = 0.025,
        ["$pp_colour_brightness"] = route == "platform" and -0.065 or -0.025,
        ["$pp_colour_contrast"] = 1.07,
        ["$pp_colour_colour"] = 0.72,
        ["$pp_colour_mulr"] = 0,
        ["$pp_colour_mulg"] = 0,
        ["$pp_colour_mulb"] = 0
    })
end

include("service.lua")
include("platoons.lua")
include("supply.lua")
include("base.lua")
