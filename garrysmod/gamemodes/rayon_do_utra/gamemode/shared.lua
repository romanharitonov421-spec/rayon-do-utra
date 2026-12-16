GM.Name = "Район до утра"
GM.Author = "Район до утра"
GM.TeamBased = false

RDU = {
    map = "gm_flatgrass",
    duration = 600,
    travelTime = 9,
    useRange = 132,
    points = {
        start = Vector(540, 154, 0),
        radio = Vector(-541, 96, 0),
        power = Vector(470, 48, 0),
        dock = Vector(600, 0, 0),
        warehouse = Vector(-600, 0, 0),
        platform = Vector(-480, -124, 0),
        launch = Vector(-450, -236, 0),
        platformEnd = Vector(534, -124, 0),
        corridor = Vector(0, 296, 0),
        spawn = Vector(437, 160, 4)
    }
}

function RDU.FindTarget(eye, aim, entities)
    local target, bestDot = nil, 0.84
    for _, ent in ipairs(entities) do
        if IsValid(ent) and ent:GetNWString("rdu_action") ~= "" then
            local offset = ent:WorldSpaceCenter() - eye
            if offset:LengthSqr() <= RDU.useRange ^ 2 then
                local dot = aim:Dot(offset:GetNormalized())
                if dot > bestDot then
                    target, bestDot = ent, dot
                end
            end
        end
    end
    return target
end
