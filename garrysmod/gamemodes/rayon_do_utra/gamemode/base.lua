-- Dimensions are in Source units. The gallery opens towards the original apron.
local start, finish = 1200, 3100
local rooms = {
    {name="Ангар",key="hangar",rule="Весь гарнизон"},
    {name="Академия",key="academy",rule="Весь гарнизон"},
    {name="Медблок",key="med",rule="Весь гарнизон"},
    {name="Инженерный отсек",key="power",rule="Капрал или инженер",rank=3,job=1},
    {name="Склад снабжения",key="stock",rule="Сержант / квартирмейстер / снабженец I",rank=4,job=4},
    {name="Командный центр",key="command",rule="Лейтенант / офицер / командир I",rank=6,job=6},
    {name="Казармы",key="quarters",rule="Весь гарнизон"},
    {name="Полигон",key="range",rule="Весь гарнизон"}
}
for i=1,4 do rooms[#rooms+1]={name="Каюта 0"..i,key="cabin",rule="Личная · на время посещения"} end
for i,r in ipairs(rooms) do
    r.id = i
    r.side = i%2==1 and 1 or -1
    r.width = i<=8 and 380 or 190
    r.x = i<=8 and 1390+math.floor((i-1)/2)*380 or 2815+math.floor((i-9)/2)*190
end

local function roomAt(p)
    if p.x<start or p.x>=finish or math.abs(p.y)<=95 or math.abs(p.y)>475 or p.z< -4 or p.z>190 then return end
    local col = p.x<2720 and math.floor((p.x-start)/380) or 4+math.floor((p.x-2720)/190)
    return rooms[2*col+(p.y>0 and 1 or 2)]
end

function RDU.InBase(pos,origin)
    if not pos or not origin then return false end
    local p = pos-origin
    return p.x>=start and p.x<finish and math.abs(p.y)<=475 and p.z>=-4 and p.z<=190
end

local function allowed(ply,r)
    if ply:GetNWInt("rdu_serial")<=0 then return false end
    if not r.rank then return true end
    local _,_,grade = RDU.ServiceRank(ply)
    if grade>=r.rank or ply:IsSuperAdmin() or ply:GetNWBool("rdu_officer") then return true end
    if r.key=="stock" and ply:GetNWBool("rdu_quartermaster") then return true end
    return ply:GetNWInt("rdu_profession")==r.job and (r.job==1 or ply:GetNWInt("rdu_skill")>=1)
end

local function station(ply,o)
    if not RDU.InBase(ply:GetPos(),o) then return end
    local pos = ply:GetPos()-o
    local eye = ply:EyePos()
    local tr = util.TraceLine({start=eye,endpos=eye+ply:GetAimVector()*RDU.useRange,filter=ply,mask=MASK_SOLID})
    if not tr.Hit then return end
    local hit = tr.HitPos-o
    local side = hit.y>0 and 1 or -1
    if hit.z<8 or hit.z>130 then return end
    local inside = roomAt(pos)
    for _,r in ipairs(rooms) do
        local dx = hit.x-r.x
        if side==r.side and math.abs(dx)<r.width/2 then
            if math.abs(math.abs(hit.y)-95)<5 and math.abs(dx)<48 then
                if inside==r then return r,"out" end
                if not inside and math.abs(pos.y)<95 then return r,"in" end
            elseif inside==r and math.abs(math.abs(hit.y)-475)<5 then
                if r.key=="range" or r.key=="command" then
                    if math.abs(dx)<155 then return r,"use",dx< -53 and 1 or dx>53 and 3 or 2 end
                elseif math.abs(dx)<82 then return r,"use" end
            end
        end
    end
end

local colors = {Color(89,207,239), Color(255,178,82), Color(174,148,255)}
local lines = {"escort","relay","rescue"}
local function rangeTime()
    return 25 + 5 * GetGlobalInt("rdu_base_rescue",0)
end
local function emergency()
    return (GetGlobalInt("rdu_base_escort",0)<0 or GetGlobalInt("rdu_stock_cells",3)==0) and RDU.AuxRemaining()==0
end

if SERVER then
    local origin, nextCheck
    local walls = Color(42,56,75)
    local trim = Color(95,119,137)
    local function object(model, x,y,z,ang,tint,solid)
        local ent = ents.Create("prop_dynamic_override")
        if not IsValid(ent) then error("[RDU] Base entity limit") end
        ent:SetModel("models/" .. model .. ".mdl")
        ent:SetPos(origin+Vector(x,y,z))
        ent:SetAngles(ang)
        if solid then ent:SetKeyValue("solid","6") end
        ent:Spawn()
        ent:SetMoveType(MOVETYPE_NONE)
        ent:SetSolid(solid and SOLID_VPHYSICS or SOLID_NONE)
        ent:SetColor(tint or color_white)
        return ent
    end

    local function plate(size,x,y,z,ang,tint)
        local ent=object("hunter/plates/plate"..size,x,y,z,ang,tint,true)
        ent:SetMaterial("models/debug/debugwhite")
    end

    local function furnish(r)
        local function put(m,x,y,z,yaw,tint)
            return object(m,r.x+x,r.side*y,z,Angle(0,r.side*(yaw or 0),0),tint,true)
        end
        local bed="props_c17/furniturebed001a"
        local locker="props_wasteland/controlroom_storagecloset001a"
        local bench="props_c17/bench01a"
        local desk="props_wasteland/controlroom_desk001b"
        if r.key=="hangar" then
            put("hunter/blocks/cube1x2x05",-92,275,26,0,colors[1])
            put("hunter/blocks/cube05x1x025",-92,291,44,0,walls)
            for _,side in ipairs({-1,1}) do
                put("hunter/blocks/cube05x1x025",-92+side*35,267,26,0,colors[2])
            end
            put("props_junk/wood_crate001a",130,305,23)
            put("props_junk/wood_crate001a",130,350,23)
        elseif r.key=="power" then
            for _,x in ipairs({-132,132}) do
                put("props_c17/furnitureboiler001a",x,366,48)
                put("props_c17/substation_transformer01d",x,264,33)
                put("props_c17/oildrum001",x,180,3)
            end
        elseif r.key=="med" or r.key=="quarters" then
            for _,s in ipairs({-1,1}) do
                for _,y in ipairs({205,303}) do
                    put(bed,s*121,y,21,s==1 and 180 or 0)
                    if r.key=="med" then put("items/healthkit",s*111,y,42) end
                end
                put(locker,140*s,414, 47,s==1 and 180 or 0)
            end
        elseif r.key=="stock" then
            r.boxes = {}
            for i=1,12 do
                local k=(i-1)%6
                local x=(i<=6 and -1 or 1)*(95+math.floor(k/3)*46)
                r.boxes[i]=object("props_junk/wood_crate001a",r.x+x,r.side*(211+(k%3)*52),23,
                    Angle(0,0,0),i<=6 and colors[1] or colors[2],false)
            end
        elseif r.key=="cabin" then
            put(bed,-60,254,21,90)
            put("props_c17/furnituredrawer001a",60,340,23,180)
            put("props_lab/citizenradio",60,340,44,180)
        elseif r.key=="command" then
            for _,s in ipairs({-1,1}) do
                put(desk,s*125,232,20,s==1 and 180 or 0)
                put("props_lab/monitor01b",s*125,232,44,s==1 and 180 or 0)
                put(locker,s*149,155,47,s==1 and 180 or 0)
            end
        elseif r.key=="academy" then
            for _,x in ipairs({-99,99}) do
                put(desk,x,313,20,90)
                for _,y in ipairs({176,238}) do put(bench,x,y,23,90) end
            end
        elseif r.key=="range" then
            put("props_lab/partsbin01",-151,180,16)
            put("props_lab/partsbin01",151,180,16)
        end
    end

    function RDU.BaseStock()
        local boxes=rooms[5].boxes
        if not boxes then return end
        for i,box in ipairs(boxes) do
            local count=GetGlobalInt(i<=6 and "rdu_stock_cells" or "rdu_stock_parts",3)
            if IsValid(box) then box:SetNoDraw((i-1)%6>=count) end
        end
    end

    function RDU.BuildBase(o)
        origin, nextCheck = o,0
        local flat, across, along = Angle(0,0,0), Angle(90,0,0), Angle(90,90,0)
        for i=0,4 do
            local x=start+190+380*i
            for _,side in ipairs({-1,1}) do
                plate("4x8",x,side*95,95,along,walls)
                plate("4x8",x,side*475,95,along,walls)
                plate("8x8",x,side*285,190,flat,trim)
                plate("8x8",x,side*285,0,flat,Color(64,79,91))
            end
            plate("4x8",x,0,190,Angle(0,90,0),trim)
            plate("4x8",x,0,0,Angle(0,90,0),Color(62,76,87))
        end
        for _,x in ipairs({1200,1580,1960,2340,2720,2910,3100}) do
            for _,side in ipairs({-1,1}) do plate("4x8",x,side*285,95,across,walls) end
        end
        plate("4x4",finish,0,95,across,walls)
        for _,r in ipairs(rooms) do
            r.owner=nil
            furnish(r)
        end
        RDU.BaseStock()
    end

    local function move(ply,x,y,yaw)
        for _,dx in ipairs({0,40,-40,65,-65}) do
            local goal=origin+Vector(x+dx,y,6)
            local tr=util.TraceHull({start=goal,endpos=goal,mins=Vector(-16,-16,0),
                maxs=Vector(16,16,72),mask=MASK_PLAYERSOLID,filter=ply})
            if not tr.Hit and not tr.StartSolid then
                ply:SetPos(goal)
                ply:SetEyeAngles(Angle(0,yaw,0))
                return true
            end
        end
        ply:ChatPrint("Проход занят. Подождите, пока он освободится.")
        return false
    end

    local function free(ply)
        local r=ply.rduCabin
        if r and r.owner==ply then
            r.owner=nil
            SetGlobalInt("rdu_cabin_"..r.id,0)
        end
        ply.rduCabin=nil
        ply.rduTrip=nil
    end

    hook.Add("PlayerDisconnected","RDU_Checkout",free)
    hook.Add("PlayerDeath","RDU_CheckoutDeath",free)

    function RDU.BaseSpawn(ply)
        free(ply)
        if not origin or ply:GetNWInt("rdu_serial")==0 then return end
        if ply:GetPData("rdu_barracks","0")=="1" then
            ply:SetNWBool("rdu_barracks",true)
            move(ply,rooms[7].x,255,-90)
        end
        ply:SetNWInt("rdu_cabin_color",math.Clamp(tonumber(ply:GetPData("rdu_cabin_color","1")) or 1,1,3))
    end

    local function range(ply,now,pad)
        local job=ply:GetNWInt("rdu_profession")
        if job==0 then return "Сначала выберите профессию в академии." end
        if (ply.rduRangeNext or 0)>now then return "Пауза · " .. math.ceil(ply.rduRangeNext-now) .. " с" end
        local run=ply.rduRun
        if not run or run.job~=job or now>=run.ends then
            run={job=job, ends=now+rangeTime(), count=0, target=pad%3+1}
            ply:SetNWInt("rdu_range_end",math.ceil(run.ends))
            ply.rduRun=run
            ply:SetNWInt("rdu_range",run.target)
            return "Активируйте четыре узла по E за " .. rangeTime() .. " с."
        end
        if pad~=run.target then return "Нужен узел " .. run.target end
        run.count=run.count+1
        if run.count==4 then
            ply.rduRun=nil
            ply.rduRangeNext=now+60
            ply:SetNWInt("rdu_range",0)
            return RDU.RangePractice(ply)
        end
        run.target=(pad-1+math.random(1,2))%3+1
        ply:SetNWInt("rdu_range",run.target)
        return "Узлов пройдено " .. run.count .. "/4"
    end

    local function usePanel(ply,r,pad,now)
        local alt=ply:KeyDown(IN_WALK)
        if r.key=="academy" then ply:ConCommand("rdu_career")
        elseif r.key=="range" then return range(ply,now,pad)
        elseif r.key=="stock" then RDU.UseDepot(ply)
        elseif r.key=="command" then return RDU.OrderDuty(lines[pad])
        elseif r.key=="power" then return RDU.StartAuxiliary()
        elseif r.key=="med" then
            if ply:GetNWInt("rdu_profession")~=2 then
                return "Медкомплект доступен медику. Профессии — F2."
            end
            ply:SetNWBool("rdu_medprep",true)
            return "Медкомплект подготовлен. Следующая стабилизация займёт 1,5 с."
        elseif r.key=="quarters" then
            if alt then ply:ConCommand("rdu_roster") return end
            local on=not ply:GetNWBool("rdu_barracks")
            if not ply:SetPData("rdu_barracks",on and "1" or "0") then return "Не удалось сохранить место появления." end
            ply:SetNWBool("rdu_barracks",on)
            return on and "Место появления — казармы." or "Место появления — стартовая площадка."
        elseif r.key=="cabin" then
            if alt then ply:ConCommand("rdu_bank shop") return end
            local choice=ply:GetNWInt("rdu_cabin_color",1)%3+1
            if not ply:SetPData("rdu_cabin_color",tostring(choice)) then return "Не удалось сохранить освещение." end
            ply:SetNWInt("rdu_cabin_color",choice)
            return "Цвет сохранён. Аварийный свет имеет приоритет."
        elseif r.key=="hangar" then
            if ply.rduTrip then return "Транспорт уже вызван." end
            if ply:GetNWBool("rdu_rescue") or ply:GetNWBool("rdu_carry") then return "Сначала сдайте груз." end
            local wait=RDU.PlatformTime()
            ply.rduTrip={field=alt,at=now+wait}
            return (alt and "К штабу рейса 17" or "К космопорту") .. " через " .. wait .. " с. Оставайтесь в ангаре."
        end
    end

    function RDU.UseBase(ply,now)
        if not origin or not RDU.InBase(ply:GetPos(),origin) then return false end
        if ply:IsBot() or (ply.rduNextDoor or 0)>now then return true end
        local r,action,pad=station(ply,origin)
        if not r then return true end
        ply.rduNextDoor=now+0.3
        if action=="out" then
            if move(ply,r.x,0,180) then free(ply) end
            return true
        end
        if not allowed(ply,r) then
            ply:ChatPrint("Допуск закрыт · " .. r.rule)
            return true
        end
        if r.key=="cabin" and IsValid(r.owner) and r.owner~=ply then
            ply:ChatPrint("Каюта занята.")
            return true
        end
        if action=="in" then
            if ply:GetNWBool("rdu_rescue") or ply:GetNWBool("rdu_carry") then
                ply:ChatPrint("Сдайте груз перед входом в отсек.")
            elseif move(ply,r.x,r.side*155,r.side*90) and r.key=="cabin" then
                r.owner=ply
                ply.rduCabin=r
                SetGlobalInt("rdu_cabin_"..r.id,ply:GetNWInt("rdu_serial"))
            end
        elseif r.key~="cabin" or r.owner==ply then
            local msg=usePanel(ply,r,pad,now)
            if msg then ply:ChatPrint(msg) end
        end
        return true
    end

    function RDU.BaseThink(now)
        if not origin or now<nextCheck then return end
        nextCheck=now+0.35
        for _,ply in ipairs(player.GetHumans()) do
            local pos=ply:GetPos()
            local r=pos and roomAt(pos-origin)
            if ply.rduCabin and ply.rduCabin~=r then free(ply) end
            if ply.rduRun and (now>=ply.rduRun.ends or r~=rooms[8] or ply:GetNWInt("rdu_profession")~=ply.rduRun.job) then
                ply.rduRun=nil
                ply:SetNWInt("rdu_range",0)
            end
            if r and ply:Alive() and (not allowed(ply,r) or (r.key=="cabin" and r.owner~=ply)) then
                if move(ply,r.x,0,180) then free(ply) end
            end
            local trip=ply.rduTrip
            if trip then
                if r~=rooms[1] or not ply:Alive() then ply.rduTrip=nil
                elseif now>=trip.at then
                    local dest=trip.field and RDU.FieldDesk+Vector(0,-100,0) or RDU.points.spawn
                    move(ply,dest.x,dest.y,trip.field and 90 or 0)
                    ply.rduTrip=nil
                end
            end
        end
    end
    return
end

local ink, white = Color(10,20,34),Color(235,244,251)
local red, green = Color(255,83,66),Color(106,236,166)
surface.CreateFont("RDU_BaseTitle",{font="DejaVu Sans",size=52,weight=900,extended=true})
surface.CreateFont("RDU_BaseSmall",{font="DejaVu Sans",size=26,weight=600,extended=true})
local function text(s,x,y,c,large)
    draw.SimpleText(s,large and "RDU_BaseTitle" or "RDU_BaseSmall",x,y,c,TEXT_ALIGN_CENTER,TEXT_ALIGN_CENTER)
end

local function rect(x,y,w,h,c)
    surface.SetDrawColor(c)
    surface.DrawRect(x,y,w,h)
end

local function access(ply,r)
    if r.key=="cabin" then
        local owner=GetGlobalInt("rdu_cabin_"..r.id,0)
        if owner>0 then return owner==ply:GetNWInt("rdu_serial"),string.format("RG-%04d",owner) end
    end
    return allowed(ply,r),r.rule
end

local function door(ply,r,o,inside,light)
    local s=inside and -r.side or r.side
    local permit,rule=access(ply,r)
    local c=(inside or permit) and green or red
    cam.Start3D2D(o+Vector(r.x,r.side*95-s*2,0),Angle(0,s==1 and 0 or 180,90),0.125)
    rect(-392,-1080,784,1080,ink)
    rect(-360,-880,720,880,Color(36,56,73))
    for _,d in ipairs({-1,1}) do
        rect(d*368-7,-1030,14,1010,c)
        rect(d*292-4,-838,8,772,light)
        for j=0,4 do rect(d*205-43,-266+j*31,86,9,light) end
    end
    rect(-5,-880,10,880,ink)
    rect(-338,-737,676,354,ink)
    text(string.format("%02d   /   %s",r.id,inside and "ВЫХОД" or "ШЛЮЗ"),0,-976,c,true)
    text(inside and "Галерея" or r.name,0,-660,white,true)
    text(inside and "Свободный выход" or rule,0,-565,c)
    text((inside or permit) and "[ E ]   ПРОЙТИ" or "ЗАКРЫТО",0,-464,c,true)
    cam.End3D2D()
end

local function panelInfo(ply,r)
    local alt="Alt + E"
    if r.key=="hangar" then
        return "Время в пути · " .. RDU.PlatformTime() .. " с","E   Космопорт     /     " .. alt .. "   Рейс 17"
    elseif r.key=="academy" then return RDU.CareerTitle(ply),"E   Профессии, практика и экзамены"
    elseif r.key=="med" then
        return ply:GetNWBool("rdu_medprep") and "Медкомплект готов · 1,5 с" or "Рейс 17 · Стабилизация за 3 с","E   Подготовить комплект медика"
    elseif r.key=="power" then
        local left=RDU.AuxRemaining()
        return left>0 and ("Резервное питание · " .. left .. " с") or emergency() and "Потеря питания" or "Основная сеть исправна",
            "E   Запустить генератор на 120 с   /   1 запчасть"
    elseif r.key=="stock" then return RDU.StockSummary(),"E   Заявки и выдача ресурсов"
    elseif r.key=="quarters" then return "Место появления · " .. (ply:GetNWBool("rdu_barracks") and "Казармы" or "Космопорт"),
        "E   Сменить место     /     " .. alt .. "   Взводы"
    elseif r.key=="cabin" then return RDU.Identity(ply),"E   Цвет света     /     " .. alt .. "   Гардероб"
    elseif r.key=="command" then
        local key=GetGlobalString("rdu_order","")
        local msg=key~="" and ("Приказ · " .. (RDU.SystemName(key) or "")) or "E   Назначить приоритет"
        return GetGlobalInt("rdu_base_relay")<0 and "Нет связи · Автономный режим" or msg, RDU.BaseSummary()
    elseif r.key=="range" then
        local active=ply:GetNWInt("rdu_range")>0
        local seconds=active and math.max(0,ply:GetNWInt("rdu_range_end")-math.floor(CurTime())) or rangeTime()
        return "Калибровка · 4 узла   /   " .. seconds .. " с","E   Начать или подтвердить узел" end
end

local function screen(ply,r,o,light)
    local scale=r.width==380 and 0.15 or 0.1
    local width=r.width==380 and 2100 or 1560
    local x=-width/2
    local a,b=panelInfo(ply,r)
    cam.Start3D2D(o+Vector(r.x,r.side*472,68),Angle(0,r.side==1 and 0 or 180,90),scale)
    rect(x,-345,width,690,ink)
    rect(x,-345,width,10,light)
    text(r.name,0,-262,light,true)
    text(a,0,-164,white,true)
    text(b,0,-80,white)
    if r.key=="range" or r.key=="command" then
        for i=1,3 do
            local dx=(i-2)*700*r.side
            local selected=r.key=="range" and ply:GetNWInt("rdu_range")==i or
                r.key=="command" and GetGlobalString("rdu_order","")==lines[i]
            local c=selected and green or light
            rect(dx-326,-10,652,260,c)
            rect(dx-318,-2,636,244,ink)
            text(r.key=="range" and ("УЗЕЛ 0"..i) or RDU.SystemName(lines[i]),dx,82,c,true)
            text(selected and "ВЫБРАН" or "[ E ]",dx,186,white)
        end
    else
        rect(x+60,0,width-120,2,light)
        text(RDU.BaseSummary(),0,84,light)
        text(RDU.BaseEffects(),0,174,white)
        text(RDU.Priority(),0,265,white)
    end
    cam.End3D2D()
end

local function illumination(ply,r)
    if emergency() then return red end
    if r and r.key=="cabin" then return colors[ply:GetNWInt("rdu_cabin_color")] or colors[1] end
    if r and (r.key=="stock" and GetGlobalInt("rdu_stock_parts")==0 or
        r.key=="command" and GetGlobalInt("rdu_base_relay")<0 or
        r.key=="range" and GetGlobalInt("rdu_base_rescue")<0) then return colors[2] end
    return GetGlobalInt("rdu_base_escort")==1 and green or colors[1]
end

local function lamp(index,pos,c)
    local l=DynamicLight(17000+index)
    if not l then return end
    l.pos=pos
    l.r,l.g,l.b=c.r,c.g,c.b
    l.brightness=2
    l.Decay=900
    l.Size=340
    l.DieTime=CurTime()+0.25
end

hook.Add("PostDrawOpaqueRenderables","RDU_BasePanels",function(depth,sky)
    if depth or sky or not GetGlobalBool("rdu_scene_ready") then return end
    local ply=LocalPlayer()
    if not IsValid(ply) then return end
    local o=GetGlobalVector("rdu_origin")
    local p=ply:GetPos()-o
    if p.x< -160 or p.x>finish+120 or math.abs(p.y)>1100 then return end
    local room=roomAt(p)
    local light=illumination(ply,room)
    if p.x<start then
        for _,s in ipairs({-1,1}) do
            cam.Start3D2D(o+Vector(start-2,s*285,95),Angle(0,-90,90),0.20)
            rect(-890,-415,1780,830,ink)
            rect(-890,-415,1780,16,light)
            text("Г А Р Н И З О Н     /     0 7",0,-260,light,true)
            for i=1,4 do
                local r=rooms[2*i-(s==1 and 1 or 0)]
                local ok=access(ply,r)
                local cx=(i-2.5)*405
                rect(cx-194,-123,388,214,Color(29,47,68))
                text("0"..r.id,cx,-62,ok and green or red,true)
                text(r.name,cx,35,white)
            end
            text("09–12   /   Личные каюты в конце галереи",0,151,white)
            text(s==1 and "ВХОД     >>>" or "<<<     ВХОД",0,259,light,true)
            cam.End3D2D()
        end
    end
    if not room and math.abs(p.y)<100 and p.x>start-240 then
        for _,r in ipairs(rooms) do
            if math.abs(p.x-r.x)<720 then door(ply,r,o,false,light) end
        end
        for i=0,4 do
            local x=start+190+i*380
            if math.abs(p.x-x)<590 then
                cam.Start3D2D(o+Vector(x,0,2.5),Angle(0,0,0),0.25)
                for _,s in ipairs({-1,1}) do rect(-748,s*287-5,1496,10,light) end
                text(string.format("0%d   /   %s",i+1,i==4 and "КАЮТЫ" or "СЕКТОР"),0,0,white,true)
                cam.End3D2D()
            end
        end
        if p.x>finish-820 then
            cam.Start3D2D(o+Vector(finish-2,0,90),Angle(0,-90,90),0.15)
            rect(-566,-475,1132,950,ink)
            text("ЖИЛОЙ БЛОК",0,-342,light,true)
            for i=9,12 do
                local n=GetGlobalInt("rdu_cabin_"..i,0)
                text(rooms[i].name .. (n>0 and "   /   Занято" or "   /   Свободно"),0,-175+(i-9)*130,n>0 and colors[2] or green,true)
            end
            text("Выход к космопорту позади",0,376,white)
            cam.End3D2D()
        end
        lamp(1,o+Vector(math.Clamp(p.x,start+64,finish-64),0,136),light)
    elseif room then
        door(ply,room,o,true,light)
        screen(ply,room,o,light)
        lamp(2,o+Vector(room.x,room.side*292,138),light)
        for _,s in ipairs({-1,1}) do
            cam.Start3D2D(o+Vector(room.x+s*(room.width/2-2.5),room.side*285,90),Angle(0,-90*s,90),0.25)
            rect(-755,-127,1510,16,light)
            rect(-755,-99,1510,5,light)
            text(string.format("07     /     %02d",room.id),0,0,light,true)
            cam.End3D2D()
        end
    end
end)

function RDU.BaseHUD(ply)
    local o=GetGlobalVector("rdu_origin")
    if not RDU.InBase(ply:GetPos(),o) then
        local goal=o+Vector(start,0,89)
        local delta=goal-ply:EyePos()
        if delta:LengthSqr()<1650^2 and delta:Dot(ply:GetAimVector())>0 then
            local mark=goal:ToScreen()
            if mark.visible then draw.SimpleTextOutlined("ГАРНИЗОН 07   •   ВХОД","RDU_Text",mark.x,mark.y,colors[1],TEXT_ALIGN_CENTER,TEXT_ALIGN_CENTER,2,ink) end
        end
        return false
    end
    local r=roomAt(ply:GetPos()-o)
    local light=illumination(ply,r)
    local title=r and r.name or "Галерея · E на шлюзе для прохода"
    if emergency() then title=title .. "   /   АВАРИЙНЫЙ СВЕТ" end
    draw.RoundedBox(5,23,22,math.min(620,ScrW()-46),93,ink)
    draw.SimpleText(title,"RDU_Text",39,33,light)
    draw.SimpleText(RDU.BaseSummary(),"RDU_Text",39,59,white)
    draw.SimpleText(RDU.StockSummary(),"RDU_Text",39,84,white)
    local x,y=ScrW()/2,ScrH()/2
    draw.RoundedBox(2,x-2,y-2,4,4,white)
    local target,action,pad=station(ply,o)
    if target then
        local label="E   /   "..target.name
        if action=="out" then label="E   /   В галерею"
        elseif action=="in" then
            local yes,rule=access(ply,target)
            if not yes then label="Закрыто · "..rule end
        elseif target.key=="command" then label="E   /   "..RDU.SystemName(lines[pad])
        elseif target.key=="range" then label="E   /   Узел "..pad
        else local _,hint=panelInfo(ply,target) label=hint end
        draw.SimpleTextOutlined(label,"RDU_Text",x,y+55,light,TEXT_ALIGN_CENTER,TEXT_ALIGN_CENTER,2,ink)
    end
    return true
end
