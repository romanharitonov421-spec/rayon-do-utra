-- One cooperative shift, independent of the flight scene and the duty rotation.
RDU.FieldDesk = Vector(0, 1470, 0)
local roles = {"Инженер", "Медик", "Разведчик", "Снабженец", "Пилот", "Командир"}
local tools = {"Регулятор", "Медкомплект", "Сканер", "Электротележка", "Пульт шаттла", "Стол штаба"}
local points = {
    Vector(-440,240,0), Vector(660,720,0), Vector(0,850,0),
    Vector(-760,650,0), Vector(430,180,0), Vector(0,0,0)
}
local clinic = Vector(740,240,0)
local bay = Vector(-240,680,0)
local lift = Vector(0,0,110)
local launch = Vector(-530,350,0)
local landing = Vector(320,730,0)
local sites = {Vector(-640,940,0), points[3], Vector(560,1080,0)}
local blue, amber, green = Color(85,218,252), Color(255,173,77), Color(90,222,141)

if CLIENT then
    local function hint(id)
        if id == 1 then
            return string.format("E сменить ток · Alt + E подтвердить · %d / %d", GetGlobalInt("rdu_dial"), GetGlobalInt("rdu_required"))
        elseif id == 2 then return "Удерживайте E у пострадавшего, затем ведите его к медпункту"
        elseif id == 3 then return "Сверьте сигнал у трёх антенн. Нажмите E у источника"
        elseif id == 4 then return "E у тележки · Сопроводите её до склада и нажмите E на ней"
        elseif id == 5 then return "E у пульта · WASD до зелёного круга · E отпустить пульт"
        elseif id == 6 then return "Груз на столе штаба · E ячейка · Alt + E запчасть" end
        return "Выберите профессию в F2"
    end

    function RDU.FieldPrompt(action)
        if action == "fielddesk" and GetGlobalFloat("rdu_field_end") == 0 then
            local wait = math.ceil(GetGlobalFloat("rdu_field_next")-CurTime())
            if wait > 0 then return "До рейса " .. wait .. " с" end
            return "Начать операцию «Рейс 17»"
        end
        return "Работа на посту · " .. (tools[LocalPlayer():GetNWInt("rdu_profession")] or "F2")
    end

    local function radar(pos)
        local x,y = ScrW()-254, ScrH()/2-98
        draw.RoundedBox(6,x,y,232,196,Color(7,20,31,245))
        draw.SimpleText("РЕЙС 17   /   W ↑", "RDU_Text",x+14,y+10,blue)
        local function dot(v,r,c)
            local cx,cy = x+116+v.x*0.15,y+112-(v.y-600)*0.15
            draw.RoundedBox(r,cx-r,cy-r,2*r,2*r,c)
        end
        dot(landing,11,green)
        dot(pos,5,amber)
    end

    hook.Add("HUDPaint","RDU_Field",function()
        local ply = LocalPlayer()
        if not IsValid(ply) or not GetGlobalBool("rdu_scene_ready") then return end
        local id = ply:GetNWInt("rdu_profession")
        if not roles[id] then return end
        local desk = GetGlobalVector("rdu_origin") + RDU.FieldDesk
        local deadline = GetGlobalFloat("rdu_field_end")
        local active = deadline > 0
        local status = GetGlobalString("rdu_post_" .. id)
        local here = ply:GetPos()
        local dest = desk
        local title = "Рейс 17   ·   Штаб"
        local wait = math.ceil(GetGlobalFloat("rdu_field_next")-CurTime())
        if not active and wait > 0 then title = "Рейс 17   ·   Перерыв " .. wait .. " с" end
        local text = ""
        if active then
            title = string.format("Рейс 17   ·   %d/6   ·   %d с   ·   %s",GetGlobalInt("rdu_field_done"),
                math.max(0,math.ceil(deadline-CurTime())), tools[id])
            dest = desk + points[id]
            text = hint(id)
            if status == "done" then
                text = "Ваш пост готов. Остальные службы завершают работу."
                dest = desk
            elseif id == 2 or id == 4 then
                dest = GetGlobalVector("rdu_target_" .. id, dest)
                if status == "treat" then
                    local left = math.max(0, math.ceil(GetGlobalFloat("rdu_treat_until")-CurTime()))
                    text = "Удерживайте E · До эвакуации " .. left .. " с"
                elseif status == "moving" then
                    dest = desk + (id == 2 and clinic or bay)
                    text = id == 2 and "Ведите пострадавшего к медпункту" or "Держитесь рядом с тележкой. В конце нажмите E"
                end
            elseif id == 3 then
                local distance = here:Distance(GetGlobalVector("rdu_signal"))
                text = "Сигнал " .. math.max(0,100-math.floor(distance/10)) .. "% · Проверьте антенну по E"
            elseif id == 6 then
                text = string.format("E ячейки (%d/6)   ·   Alt + E запчасти (%d/6)", GetGlobalInt("rdu_stock_cells"), GetGlobalInt("rdu_stock_parts"))
            elseif id == 5 and ply:GetNWBool("rdu_flying") then
                radar(GetGlobalVector("rdu_shuttle")-desk)
            end
            if status == "npc" then text = "На посту помощник. Подойдите, чтобы сменить его." end
        end
        local delta = dest-here
        local angle = math.AngleDifference(delta:Angle().y,ply:EyeAngles().y)
        local direction = math.abs(angle)>135 and "позади" or angle>35 and "слева" or angle< -35 and "справа" or "впереди"
        local y = ScrH()-132
        local distance = math.floor(delta:Length()/52)
        title = title .. "   ·   " .. (distance < 2 and "рядом" or direction .. " ~" .. distance .. " м")
        surface.SetFont("RDU_Text")
        local w = math.max(surface.GetTextSize(title),surface.GetTextSize(text))+30
        draw.RoundedBox(4,25,y,w,active and 60 or 34,Color(8,16,24,235))
        draw.SimpleText(title,"RDU_Text",39,y+6,blue)
        if active then draw.SimpleText(text,"RDU_Text",39,y+32,color_white) end
    end)
end

hook.Add("SetupMove","RDU_RemoteFlight",function(ply,mv)
    if ply:GetNWBool("rdu_flying") then
        mv:SetForwardSpeed(0)
        mv:SetSideSpeed(0)
    end
end)
if CLIENT then return end

local mission
local cooldown = 0
local function notify(text) PrintMessage(HUD_PRINTTALK,"[Рейс 17] " .. text) end

local function spawn(model, offset, name, color, id, class)
    local ent = ents.Create(class or "prop_dynamic_override")
    if not IsValid(ent) then error("Рейс 17: " .. (class or model)) end
    local m = mission
    m.objects[#m.objects+1] = ent
    if model then ent:SetModel("models/" .. model .. ".mdl") end
    ent:SetPos(m.desk+offset)
    ent:Spawn()
    if ent:IsNPC() then
        ent:SetNPCState(NPC_STATE_SCRIPT)
        ent:SetKeyValue("SquadName","")
    end
    ent:SetMoveType(MOVETYPE_NONE)
    ent:SetSolid(SOLID_NONE)
    ent:SetColor(color)
    if name then
        ent:SetNWBool("rdu_scene",true)
        ent:SetNWString("rdu_label",name)
    end
    if id then
        ent.rduPost = id
        ent:SetNWString("rdu_action","fieldtool")
        m.targets[#m.targets+1] = ent
    end
    return ent
end

local function status(t,value)
    if t.status == value then return end
    t.status = value
    SetGlobalString("rdu_post_" .. t.id, value)
end

local function release(t)
    if t.id == 5 and IsValid(t.user) then t.user:SetNWBool("rdu_flying",false) end
    if IsValid(t.drone) then t.drone:Remove() end
    t.user, t.drone, t.since = nil,nil,nil
    t.landing = nil
    if t.status ~= "done" then status(t,"open") end
end

local function close(now,won)
    local m = mission
    mission = nil
    for _,t in ipairs(m.posts) do release(t) end
    for _,ent in ipairs(m.objects) do if IsValid(ent) then ent:Remove() end end
    SetGlobalFloat("rdu_field_end",0)
    cooldown = now + (won and 90 or 5)
    SetGlobalFloat("rdu_field_next",cooldown)
    if not won then return notify("Операция остановлена. Склад не изменился.") end
    notify("Эвакуация завершена. Следующий рейс через 90 с.")
    RDU.FieldDelivery(m.resource)
    RDU.RewardTeam(m.team,"duty","field")
end

local function complete(t,ply)
    if t.status == "done" then return end
    local m = mission
    if ply then RDU.MarkContribution(m.team,ply) end
    m.done = m.done+1
    SetGlobalInt("rdu_field_done",m.done)
    status(t,"done")
    release(t)
    for _,ent in ipairs(m.targets) do
        if ent.rduPost == t.id then
            ent:SetNWString("rdu_action","")
            ent:SetColor(green)
        end
    end
    notify(roles[t.id] .. " · " .. (ply and RDU.Identity(ply) or "дрон-помощник") .. " · Готово " .. m.done .. "/6")
end

local function build()
    local m = mission
    for i=1,6 do
        local t = {id=i, freeSince=m.start}
        m.posts[i] = t
        status(t,"open")
    end
    local p = m.posts
    p[1].ent = spawn("props_c17/consolebox01a",points[1],"Щит · Регулятор",amber,1)
    m.dial, m.required = 1,math.random(2,5)
    SetGlobalInt("rdu_dial",1)
    SetGlobalInt("rdu_required",m.required)
    p[2].ent = spawn("humans/group03/male_04",points[2],"Пострадавший",amber,2,"npc_citizen")
    spawn("items/healthkit",clinic+Vector(0,0,15),"Медпункт",green)
    spawn("hunter/plates/plate2x3",clinic,nil,green)
    local which = math.random(#sites)
    for i,pos in ipairs(sites) do
        local node = spawn("props_lab/citizenradio",pos+Vector(0,0,18),"Антенна " .. i,blue,3)
        if i==which then p[3].ent = node end
    end
    SetGlobalVector("rdu_signal",p[3].ent:GetPos())
    p[4].ent = spawn("props_junk/wood_crate001a",points[4]+Vector(0,0,31),"Электротележка",amber,4)
    p[4].base = spawn("hunter/plates/plate1x1",points[4]+Vector(0,0,9),nil,blue)
    spawn("hunter/plates/plate2x3",bay,"Приём груза",green)
    p[5].ent = spawn("props_lab/monitor02",points[5]+Vector(0,0,32),"Пульт шаттла",blue,5)
    spawn("hunter/plates/plate2x3",landing,"Посадочная зона",green)
    m.ship = spawn("hunter/blocks/cube1x2x05",launch+lift,"Шаттл 17",blue)
    local function part(shape,offset,tint)
        local piece = spawn("hunter/blocks/" .. shape,launch+lift+offset,nil,tint)
        piece:SetParent(m.ship)
        return piece
    end
    part("cube05x1x025",Vector(0,14,16),Color(29,56,81))
    part("cube05x05x025",Vector(0,-24,16),Color(222,235,240))
    for _,side in ipairs({-1,1}) do
        part("cube05x1x025",Vector(side*35,-10,0),Color(222,235,240))
        part("cube025x1x025",Vector(side*50,-18,4),amber)
        part("cube025x025x025",Vector(side*50,-44,4),blue)
    end
    SetGlobalVector("rdu_shuttle",m.ship:GetPos())
    for _,i in ipairs({2,4}) do SetGlobalVector("rdu_target_" .. i,p[i].ent:GetPos()) end
end

function RDU.FieldOrder(ply,origin,now)
    if ply:IsBot() then return end
    local id = ply:GetNWInt("rdu_profession")
    if not roles[id] then return ply:ChatPrint("Выберите профессию в F2.") end
    if not mission then
        if now < cooldown then return ply:ChatPrint("Следующий рейс через " .. math.ceil(cooldown-now) .. " с.") end
        mission = {desk=origin+RDU.FieldDesk, start=now, last=now, roster=now, objects={}, targets={}, posts={}, team={}, done=0}
        local ok,err = pcall(build)
        if not ok then
            close(now,false)
            ErrorNoHalt(tostring(err) .. "\n")
            return
        end
        SetGlobalFloat("rdu_field_end",now+180)
        SetGlobalInt("rdu_field_done",0)
        return notify("На площадке у штаба открыты шесть постов. Выберите профессию в F2. Срок — 180 с.")
    end
    if now >= mission.start + 180 then return end
    local t = mission.posts[6]
    if id ~= 6 or t.status == "done" then return ply:ChatPrint("Ваш инструмент — " .. tools[id] .. ". Следуйте указателю.") end
    mission.resource = ply:KeyDown(IN_WALK) and "parts" or "cells"
    notify(mission.resource=="cells" and "Приоритет — энергоячейки." or "Приоритет — запчасти.")
    complete(t,ply)
end

local function nearby(ply,ent)
    return ply:GetPos():DistToSqr(ent:GetPos()) <= 155^2
end

function RDU.UseField(ply, now)
    local m = mission
    if not m or ply:IsBot() then return false end
    local pilot = m.posts[5]
    if pilot.user==ply then release(pilot) return true end
    local target = RDU.FindTarget(ply:EyePos(),ply:GetAimVector(),m.targets)
    if not IsValid(target) then return false end
    local id = target.rduPost
    local t = m.posts[id]
    if t.status=="done" or now>=m.start+180 then return true end
    if ply:GetNWInt("rdu_profession") ~= id then
        ply:ChatPrint("Этот пост обслуживает " .. roles[id] .. ".")
        return true
    end
    if IsValid(t.user) and t.user ~= ply then
        ply:ChatPrint("Пост уже занят.")
        return true
    end
    if IsValid(t.drone) then release(t) end
    t.freeSince = now
    if id == 1 then
        if not ply:KeyDown(IN_WALK) then
            m.dial = m.dial%5+1
            SetGlobalInt("rdu_dial",m.dial)
        elseif m.dial == m.required then complete(t,ply)
        else ply:ChatPrint("Значения регулятора не совпадают.") end
    elseif id == 2 then
        if not t.user then
            t.user, t.since = ply, now
            status(t,"treat")
            t.duration = ply:GetNWBool("rdu_medprep") and 1.5 or 3
            SetGlobalFloat("rdu_treat_until",now+t.duration)
            ply:ChatPrint("Удерживайте E у пострадавшего · " .. t.duration .. " с.")
        end
    elseif id == 3 then
        if target == t.ent then complete(t,ply)
        else ply:ChatPrint("Фоновый шум. Сигнал сильнее у другой антенны.") end
    elseif id == 4 then
        if not t.user then
            t.user = ply
            status(t,"moving")
        elseif t.ent:GetPos():DistToSqr(m.desk+bay) < 55^2 then
            complete(t,ply)
        end
    elseif id == 5 then
        t.user = ply
        ply:SetNWBool("rdu_flying",true)
    end
    return true
end

local function advance(ent, goal, step)
    local delta = goal-ent:GetPos()
    if delta:LengthSqr() <= step*step then
        ent:SetPos(goal)
        return true
    end
    ent:SetPos(ent:GetPos()+delta:GetNormalized()*step)
    return false
end

local function moveCart(t,dt)
    local arrived = advance(t.ent,mission.desk+bay+Vector(0,0,31),dt*90)
    t.base:SetPos(t.ent:GetPos()-Vector(0,0,22))
    return arrived
end

local function land(t,dt)
    local m = mission
    local pad = m.desk+landing
    if not t.landing and m.ship:GetPos():DistToSqr(pad+lift) <= 65^2 then t.landing=true end
    if t.landing and advance(m.ship,pad+Vector(0,0,18),dt*68) then complete(t,t.user) end
    SetGlobalVector("rdu_shuttle",m.ship:GetPos())
end

local function manual(t,now,dt)
    local ply, m = t.user, mission
    if not IsValid(ply) or not ply:Alive() or ply:GetNWInt("rdu_profession")~=t.id then
        release(t)
        return
    end
    if t.id==2 then
        if t.status~="moving" then
            if not nearby(ply,t.ent) or not ply:KeyDown(IN_USE) then release(t) return end
            if now-t.since >= t.duration then
                ply:SetNWBool("rdu_medprep",false)
                status(t,"moving")
                ply:ChatPrint("Пострадавший готов. Идите к медпункту, не отрывайтесь.")
            end
        else
            local delta = ply:GetPos()-t.ent:GetPos()
            if delta:LengthSqr()>350^2 then release(t) return end
            if delta:LengthSqr()>44^2 then
                advance(t.ent,Vector(ply:GetPos().x,ply:GetPos().y,m.desk.z),dt*165)
            end
            if t.ent:GetPos():DistToSqr(m.desk+clinic)<90^2 then complete(t,ply) end
        end
    elseif t.id==4 then
        if not nearby(ply,t.ent) then release(t) return end
        moveCart(t,dt)
    elseif t.id==5 then
        if not nearby(ply,t.ent) then release(t) return end
        if not t.landing then
            local x = (ply:KeyDown(IN_MOVERIGHT) and 1 or 0)-(ply:KeyDown(IN_MOVELEFT) and 1 or 0)
            local y = (ply:KeyDown(IN_FORWARD) and 1 or 0)-(ply:KeyDown(IN_BACK) and 1 or 0)
            local p = m.ship:GetPos()-m.desk+Vector(x,y,0):GetNormalized()*(dt*145)
            m.ship:SetPos(m.desk+Vector(math.Clamp(p.x,-660,660),math.Clamp(p.y,140,1060),lift.z))
        end
        land(t,dt)
    end
end

local function assist(t,now,dt)
    local m = mission
    local drone = t.drone
    local goal = t.ent and t.ent:GetPos() or m.desk
    if not t.since then
        if not advance(drone,goal+Vector(0,0,86),dt*180) then return end
        t.since = now
    end
    if now-t.since < 4 then return end
    if t.id==5 then
        if not t.landing then advance(m.ship,m.desk+landing+lift,dt*110) end
        land(t,dt)
        return
    end
    if t.id==2 or t.id==4 then
        local arrived
        if t.id==2 then arrived = advance(t.ent,m.desk+clinic,dt*110)
        else arrived = moveCart(t,dt) end
        drone:SetPos(t.ent:GetPos()+Vector(0,0,86))
        if not arrived then return end
    end
    complete(t)
end

function RDU.OnField(ply)
    return mission and ply:GetPos():DistToSqr(mission.desk+Vector(0,550,0)) < 1150^2
end

local function staff(now)
    local m, present, count = mission, {}, 0
    for _,ply in ipairs(player.GetHumans()) do
        local id = ply:GetNWInt("rdu_profession")
        if ply:Alive() and roles[id] and RDU.OnField(ply) then
            count = count+1
            present[id] = true
        end
    end
    if count==0 then
        for _,t in ipairs(m.posts) do if t.user then release(t) end end
        m.emptySince = m.emptySince or now
        if now-m.emptySince >= 10 then close(now,false) end
        return false
    end
    m.emptySince = nil
    for _,t in ipairs(m.posts) do
        if t.status~="done" then
            if present[t.id] then
                t.freeSince = now
                if t.drone then release(t) end
            elseif not t.user and not IsValid(t.drone) and now-t.freeSince >= (count<6 and 12 or 30) then
                local ok,bot = pcall(spawn,nil,Vector((t.id-3)*80,80,95),"Помощник · " .. roles[t.id],blue,nil,"npc_cscanner")
                if not ok then
                    close(now,false)
                    ErrorNoHalt(tostring(bot) .. "\n")
                    return false
                end
                t.drone, t.since = bot,nil
                status(t,"npc")
            end
        end
    end
    return true
end

function RDU.FieldThink(now)
    local m = mission
    if not m or now-m.last<0.095 then return end
    local dt = math.min(now-m.last,0.25)
    m.last = now
    if m.done==6 then return close(now,next(m.team)~=nil) end
    if now>=m.start+180 then return close(now,false) end
    if not IsValid(m.ship) or not IsValid(m.posts[4].base) then return close(now,false) end
    for _,ent in ipairs(m.targets) do if not IsValid(ent) then return close(now,false) end end
    if now>=m.roster then
        m.roster=now+1
        if not staff(now) then return end
    end
    if m.emptySince then return end
    for _,t in ipairs(m.posts) do
        if t.user then manual(t,now,dt)
        elseif IsValid(t.drone) then assist(t,now,dt) end
        if (t.id==2 or t.id==4) and (t.user or t.drone or t.status=="done") then
            SetGlobalVector("rdu_target_" .. t.id,t.ent:GetPos())
        end
    end
end

hook.Add("PlayerDisconnected","RDU_FieldDeparture",function(ply)
    if not mission then return end
    for _,t in ipairs(mission.posts) do if t.user==ply then release(t) end end
    local others = false
    for _,p in ipairs(player.GetHumans()) do if p~=ply then others=true break end end
    if not others then close(CurTime(),false) end
end)
