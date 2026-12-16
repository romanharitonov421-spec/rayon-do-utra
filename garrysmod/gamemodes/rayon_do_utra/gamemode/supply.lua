-- A request belongs to a live platoon and its applicant, not a reusable callsign.
local options = {"escort", "relay", "rescue"}
local titles = {
    escort = "Энергия · 1 ячейка",
    relay = "Связь · 1 ячейка",
    rescue = "Разведка · 1 запчасть"
}

local function unit(ply)
    return ply:GetNWString("rdu_platoon", "Основной")
end

local function command(ply)
    return ply:GetNWBool("rdu_officer") or ply:IsSuperAdmin()
end

local function canApply(ply)
    return unit(ply) == "Основной" or ply:GetNWBool("rdu_leader")
end

local function reviewer(ply)
    return ply:GetNWBool("rdu_quartermaster") or command(ply)
end

if SERVER then
    local requests, serial = {}, 0
    local quartermaster
    local history = {}

    local function close(ply, reason)
        if not requests[ply] then return end
        requests[ply] = nil
        if IsValid(ply) then
            ply:SetNWString("rdu_request", "")
            ply:SetNWInt("rdu_ticket", 0)
            ply:SetNWBool("rdu_approved", false)
            ply:ChatPrint(reason)
        end
    end

    function RDU.LeaveSupply(ply)
        close(ply, "Заявка снята при выходе из взвода.")
    end

    hook.Add("PlayerDisconnected", "RDU_SupplyLeave", function(ply)
        requests[ply] = nil
        if quartermaster == ply then quartermaster = nil end
    end)

    local function appoint(target)
        if IsValid(quartermaster) then
            quartermaster:SetNWBool("rdu_quartermaster", false)
            quartermaster:ChatPrint("Смена квартирмейстера завершена.")
        end
        quartermaster = target
        if target then
            target:SetNWBool("rdu_quartermaster", true)
            target:ChatPrint("Вы квартирмейстер. Откройте очередь заявок по F4.")
        end
    end

    local function apply(ply, key)
        if not titles[key] then return end
        if not canApply(ply) then return ply:ChatPrint("Заявку подаёт командир взвода.") end
        for _, order in pairs(requests) do
            if order.unit == unit(ply) then return ply:ChatPrint("У взвода уже есть заявка.") end
        end
        local reason = RDU.IssueBlock(key)
        if reason then return ply:ChatPrint(reason) end
        serial = serial + 1
        local order = {id = serial, unit = unit(ply), key = key}
        requests[ply] = order
        ply:SetNWString("rdu_request", key)
        ply:SetNWInt("rdu_ticket", serial)
        ply:SetNWBool("rdu_approved", false)
        timer.Simple(300, function()
            if requests[ply] == order then close(ply, "Истекли 5 минут на получение заявки.") end
        end)
        ply:ChatPrint("Заявка №" .. serial .. " принята. Статус в F4.")
        for _, member in ipairs(player.GetHumans()) do
            if member ~= ply and reviewer(member) then
                member:ChatPrint("F4 · Заявка взвода " .. order.unit .. " · " .. titles[key])
            end
        end
    end

    concommand.Add("rdu_supply", function(ply, _, args)
        local action, arg = args[1], args[2]
        if IsValid(ply) then
            if ply:IsBot() or ply:GetNWInt("rdu_serial") <= 0 then return end
            if (ply.rduSupplyNext or 0) > CurTime() then return end
            ply.rduSupplyNext = CurTime() + 0.4
        elseif action ~= "appoint" then return end
        if action == "appoint" then
            if IsValid(ply) and not command(ply) then return end
            if arg == "0" then return appoint(nil) end
            for _, member in ipairs(player.GetHumans()) do
                local id = member:GetNWInt("rdu_serial")
                if id > 0 and id == tonumber(arg) then return appoint(member) end
            end
            return
        end
        if action == "ask" then return apply(ply, arg) end
        if action == "cancel" then
            if requests[ply] and requests[ply].id == tonumber(arg) then close(ply, "Заявка отозвана.") end
            return
        end
        if not reviewer(ply) then return end
        for owner, order in pairs(requests) do
            if order.id == tonumber(arg) and owner ~= ply then
                if action == "reject" then return close(owner, "Служба снабжения отклонила заявку.") end
                if action ~= "approve" or order.approved then return end
                local reason = RDU.IssueBlock(order.key)
                if reason then return ply:ChatPrint(reason) end
                order.approved = RDU.Identity(ply)
                owner:SetNWBool("rdu_approved", true)
                owner:ChatPrint("Одобрено. Нажмите E у терминала снабжения рядом со складом.")
                return
            end
        end
    end)

    function GM:ShowSpare2(ply)
        ply:ConCommand("rdu_logistics")
    end

    -- Only called through the server's range and aim check in KeyPress.
    function RDU.UseDepot(ply)
        local order = requests[ply]
        if not order then return GM:ShowSpare2(ply) end
        if order.unit ~= unit(ply) or not canApply(ply) then return RDU.LeaveSupply(ply) end
        if not order.approved and player.GetHumans()[2] then
            return ply:ChatPrint("Дождитесь решения квартирмейстера или командования.")
        end
        local reason = RDU.IssueStock(order.key, order.unit, order.id)
        if reason then return ply:ChatPrint(reason) end
        local entry = string.format("№%d · %s · %s · %s · Выдал %s",
            order.id, order.unit, RDU.Identity(ply), titles[order.key], order.approved or "терминал")
        table.insert(history, 1, entry)
        history[6] = nil
        for i, record in ipairs(history) do SetGlobalString("rdu_issue_" .. i, record) end
        close(ply, "Заявка исполнена. Ресурс направлен в систему гарнизона.")
    end
    return
end

local panel
concommand.Add("rdu_logistics", function()
    if IsValid(panel) then panel:Close() return end
    local me = LocalPlayer()
    panel = vgui.Create("DFrame")
    panel:SetTitle("F4   •   Служба снабжения")
    panel:SetSize(math.min(690, ScrW()-20), math.min(580, ScrH()-20))
    panel:Center()
    panel:MakePopup()
    local scroll = vgui.Create("DScrollPanel", panel)
    scroll:Dock(FILL)
    local function row(text, action, arg)
        local item = scroll:Add(action and "DButton" or "DLabel")
        item:Dock(TOP)
        item:DockMargin(12,5,12,0)
        item:SetText(text)
        if action then
            item:SetTall(29)
            item.DoClick = function() RunConsoleCommand("rdu_supply", action, tostring(arg)) end
        else
            item:SetFont("RDU_Text")
            item:SetWrap(true)
            item:SetAutoStretchVertical(true)
        end
    end
    local last, nextUpdate = "", 0
    local think = panel.Think
    panel.Think = function(self)
        think(self)
        if CurTime() < nextUpdate then return end
        nextUpdate = CurTime() + 0.4
        local members, orders, manager = {}, {}, "не назначен"
        local humans = player.GetHumans()
        local snapshot = {RDU.StockSummary(), RDU.BaseSummary(), tostring(#humans), tostring(command(me))}
        for _, p in ipairs(humans) do
            if p:GetNWInt("rdu_serial") > 0 then
                members[#members+1] = p
                local name = RDU.Identity(p)
                if p:GetNWBool("rdu_quartermaster") then manager = name end
                local key, id = p:GetNWString("rdu_request"), p:GetNWInt("rdu_ticket")
                local status = p:GetNWBool("rdu_approved") and "Одобрено" or "На проверке"
                snapshot[#snapshot+1] = name .. unit(p) .. tostring(canApply(p)) .. key .. id .. status
                if titles[key] and id > 0 then
                    orders[#orders+1] = {owner=p, id=id, text="№" .. id .. "  " .. unit(p) .. "  ·  " .. name .. "\n" .. titles[key] .. "  ·  " .. status}
                end
            end
        end
        local entries = {}
        for i=1,5 do
            local entry = GetGlobalString("rdu_issue_" .. i, "")
            if entry ~= "" then entries[#entries+1] = entry end
        end
        local stamp = table.concat(snapshot, "|") .. manager .. table.concat(entries, "|")
        if stamp == last then return end
        last = stamp
        scroll:Clear()
        row(snapshot[1])
        row(snapshot[2])
        row("Квартирмейстер — " .. manager)
        row("Выдача переводит исправную систему из нормы в резерв. Заявка действует 5 минут. Заберите ресурс по E у терминала снабжения. До выдачи запас общий.")
        if #humans == 1 then row("Вы один. Терминал выдаст ресурс без согласования.") end
        if canApply(me) and me:GetNWInt("rdu_ticket") == 0 then
            for _, key in ipairs(options) do row("Запросить  ·  " .. titles[key], "ask", key) end
        elseif not canApply(me) then row("Подать заявку может командир вашего взвода.") end
        row("Заявки подразделений  ·  " .. #orders)
        table.sort(orders, function(a,b) return a.id < b.id end)
        for _, order in ipairs(orders) do
            row(order.text)
            if order.owner == me then
                row("Отозвать №" .. order.id, "cancel", order.id)
            elseif reviewer(me) then
                if not order.owner:GetNWBool("rdu_approved") then row("Одобрить №" .. order.id, "approve", order.id) end
                row("Отклонить №" .. order.id, "reject", order.id)
            end
        end
        if #entries > 0 then
            row("Последние выдачи на этой карте")
            for _, entry in ipairs(entries) do row(entry) end
        end
        if command(me) then
            row("Назначение на смену")
            for _, p in ipairs(members) do
                if p:GetNWBool("rdu_quartermaster") then row("Завершить смену", "appoint", 0)
                else row("Назначить  ·  " .. RDU.Identity(p), "appoint", p:GetNWInt("rdu_serial")) end
            end
        end
    end
end)
