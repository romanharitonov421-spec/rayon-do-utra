local Round = {}
Round.__index = Round

function Round.new()
    return setmetatable({
        phase = "idle",
        route = "off",
        selected = "platform",
        cargo = {
            {location = "ground"},
            {location = "ground"}
        },
        delivered = 0
    }, Round)
end

function Round:Start(now, duration)
    if self.phase ~= "idle" then return false end
    self.phase = "active"
    self.deadline = now + duration
    return true
end

function Round:Tick(now)
    if self.phase == "active" and now >= self.deadline then
        self.phase = "lost"
    end
end

function Round:CyclePower()
    if self.phase ~= "active" or self.route ~= "off" then return false end
    self.selected = self.selected == "platform" and "corridor" or "platform"
    return true
end

function Round:CommitPower()
    if self.phase ~= "active" or self.route ~= "off" then return false end
    self.route = self.selected
    return true
end

function Round:HeldBy(player)
    for id, box in ipairs(self.cargo) do
        if box.carrier == player then return id end
    end
end

function Round:Pick(id, player)
    local box = self.cargo[id]
    if self.phase ~= "active" or self:HeldBy(player) or box.location ~= "ground" then
        return false
    end
    box.location, box.carrier = "held", player
    return true
end

function Round:Drop(player)
    local id = self:HeldBy(player)
    if id then
        self.cargo[id].location, self.cargo[id].carrier = "ground", nil
    end
    return id
end

function Round:Cross(player)
    local id = self:HeldBy(player)
    if self.phase == "active" and self.route == "corridor" and id then
        self.cargo[id].cleared = true
    end
end

function Round:Load(player)
    local id = self:HeldBy(player)
    if self.phase ~= "active" or self.route == "corridor" or not id then return false end
    self.cargo[id].location, self.cargo[id].carrier = "loaded", nil
    return id
end

function Round:Unload()
    if self.phase ~= "active" or self.route ~= "corridor" then return end
    local unloaded = {}
    for id, box in ipairs(self.cargo) do
        if box.location == "loaded" then
            box.location = "ground"
            unloaded[#unloaded + 1] = id
        end
    end
    return unloaded
end

function Round:Deliver(player)
    local id = self:HeldBy(player)
    if self.phase ~= "active" or self.route ~= "corridor"
        or not id or not self.cargo[id].cleared then return false end
    self.cargo[id].location, self.cargo[id].carrier = "delivered", nil
    self.delivered = self.delivered + 1
    if self.delivered == #self.cargo then self.phase = "won" end
    return id
end

function Round:Dispatch()
    if self.phase ~= "active" or self.route ~= "platform" or self.inTransit then return false end
    for _, box in ipairs(self.cargo) do
        if box.location ~= "loaded" then return false end
    end
    self.inTransit = true
    return true
end

function Round:Arrive()
    if self.phase ~= "active" or not self.inTransit then return false end
    for _, box in ipairs(self.cargo) do box.location = "delivered" end
    self.delivered, self.inTransit, self.phase = #self.cargo, false, "won"
    return true
end

return Round
