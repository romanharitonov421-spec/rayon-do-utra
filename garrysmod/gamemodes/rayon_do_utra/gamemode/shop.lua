-- IDs are stored in the ledger. Keep them stable across catalogue updates.
local catalog = {
    [1] = {slot="uniform", name="Городская форма", group="group01", price=120},
    [2] = {slot="uniform", name="Полевая форма медика", group="group03m", price=240},
    [3] = {slot="badge", name="Полярная звезда", tint=Color(97,220,255), price=60},
    [4] = {slot="badge", name="Янтарный рассвет", tint=Color(255,181,76), price=100},
    [5] = {slot="badge", name="Туманность", tint=Color(201,156,255), price=150}
}
RDU.Catalog = catalog

function RDU.UniformModel(base, id)
    local item = catalog[id]
    if not item or not item.group then return base end
    return (base:gsub("/group03/", "/" .. item.group .. "/"))
end

function RDU.TransferAmount(text)
    if not text or not text:match("^[1-9]%d*$") or #text > 5 then return end
    local n = tonumber(text)
    if n <= 10000 then return n end
end

if SERVER then return end

local function badge(x, y, id, name)
    local item = catalog[id]
    if not item or not item.tint then return end
    surface.SetFont("RDU_Text")
    local width = math.max(surface.GetTextSize(name), surface.GetTextSize(item.name)) + 36
    draw.RoundedBox(5, x-width/2, y, width, 56, Color(8,16,24,239))
    draw.RoundedBox(2, x-width/2, y, 4, 56, item.tint)
    draw.SimpleText(name, "RDU_Text", x, y+5, color_white, TEXT_ALIGN_CENTER)
    draw.SimpleText(item.name, "RDU_Text", x, y+29, item.tint, TEXT_ALIGN_CENTER)
end

hook.Add("HUDPaint", "RDU_Insignia", function()
    local me = LocalPlayer()
    if not IsValid(me) then return end
    local target = me:GetEyeTrace().Entity
    if not IsValid(target) or not target:IsPlayer() or target == me then return end
    if me:GetPos():DistToSqr(target:GetPos()) > 450^2 then return end
    local id = target:GetNWInt("rdu_badge")
    if id > 0 then badge(ScrW()/2, ScrH()/2-112, id, RDU.Identity(target)) end
end)

local shop, transfer
local lastItem = 1
local function add(parent, kind, text, height)
    local w = parent:Add(kind)
    w:Dock(TOP)
    w:DockMargin(8,5,8,0)
    w:SetTall(height or 31)
    w:SetText(text)
    return w
end

function RDU.OpenShop(balance, revision, owned, equipped)
    if IsValid(shop) then shop:Remove() end
    shop = vgui.Create("DFrame")
    shop:SetSize(math.min(760, ScrW()-20), math.min(510, ScrH()-20))
    shop:Center()
    shop:SetTitle("Магазин гарнизона    /    " .. balance .. " кр.")
    shop:MakePopup()
    local me = LocalPlayer()
    local base = me:GetNWString("rdu_base_model", me:GetModel())
    local preview = vgui.Create("DModelPanel", shop)
    preview:Dock(LEFT)
    preview:SetWide(math.floor(shop:GetWide()*0.4))
    preview:SetCamPos(Vector(112,22,42))
    preview:SetLookAt(Vector(0,0,37))
    preview:SetFOV(41)
    preview.LayoutEntity = function(_, ent)
        ent:SetAngles(Angle(0, math.sin(CurTime()*0.7)*35, 0))
    end
    local choices = vgui.Create("DScrollPanel", shop)
    choices:Dock(FILL)
    local selected = 1
    local action
    local function selectItem(id)
        selected = id
        lastItem = id
        local item = catalog[id]
        preview:SetModel(RDU.UniformModel(base, item.group and id or equipped.uniform))
        local wearing = equipped[item.slot] == id
        local canBuy = balance >= item.price
        local text = wearing and "Снять" or owned[id] and "Надеть" or canBuy and "Купить" or "Недостаточно кредитов"
        action:SetText(text .. "   ·   " .. item.name)
        action:SetEnabled(owned[id] or canBuy)
    end
    preview.PaintOver = function(_, w, h)
        badge(w/2, h-64, catalog[selected].tint and selected or equipped.badge, RDU.Identity(me))
    end
    add(choices, "DLabel", "Примерка бесплатна. Выберите предмет."):SetFont("RDU_Text")
    for id, item in ipairs(catalog) do
        if id == 1 then add(choices, "DLabel", "ФОРМА") end
        if id == 3 then add(choices, "DLabel", "НАШИВКА  /  Видна при наведении") end
        local status = equipped[item.slot] == id and "Надето" or owned[id] and "В гардеробе" or item.price .. " кр."
        add(choices, "DButton", item.name .. "     ·     " .. status).DoClick = function() selectItem(id) end
    end
    action = add(choices, "DButton", "", 40)
    action.DoClick = function()
        local id = selected
        local item = catalog[id]
        local function send(verb)
            if not IsValid(action) then return end
            RunConsoleCommand("rdu_shop", verb, tostring(id), revision)
        end
        if owned[id] then return send(equipped[item.slot] == id and "reset" or "wear") end
        Derma_Query(item.name .. " за " .. item.price .. " кр.\nОстанется " .. (balance-item.price) .. " кр.",
            "Подтвердить покупку", "Купить", function() send("buy") end, "Отмена")
    end
    add(choices, "DButton", "Вернуться в банк").DoClick = function()
        shop:Close()
        RunConsoleCommand("rdu_bank")
    end
    selectItem(lastItem)
end

function RDU.OpenTransfer(balance, revision)
    if IsValid(transfer) then transfer:Remove() end
    transfer = vgui.Create("DFrame")
    transfer:SetTitle("Перевод   /   Доступно " .. balance .. " кр.")
    transfer:SetSize(math.min(430, ScrW()-20), 218)
    transfer:Center()
    transfer:MakePopup()
    local recipient
    local list = add(transfer, "DComboBox", "Выберите игрока онлайн")
    local found = false
    for _, p in ipairs(player.GetHumans()) do
        if p ~= LocalPlayer() and p:GetNWInt("rdu_serial") > 0 then
            list:AddChoice(RDU.Identity(p), p)
            found = true
        end
    end
    if not found then list:SetText("Нет других зарегистрированных игроков") end
    local input = add(transfer, "DTextEntry", "")
    input:SetPlaceholderText("Сумма от 1 до 10 000 кредитов")
    local hint = add(transfer, "DLabel", "Без комиссии. Получатель должен быть онлайн.")
    local send = add(transfer, "DButton", "Проверить перевод")
    send:SetEnabled(false)
    local function update()
        local n = RDU.TransferAmount(input:GetValue())
        local valid = n and n <= balance
        send:SetEnabled(valid and IsValid(recipient) or false)
        hint:SetText(valid and ("Останется " .. (balance-n) .. " кр.") or "Проверьте сумму и доступный баланс.")
    end
    list.OnSelect = function(_, _, _, p) recipient = p update() end
    input.OnChange = update
    send.DoClick = function()
        local n = RDU.TransferAmount(input:GetValue())
        if not IsValid(recipient) or not n or n > balance then return end
        local id = recipient:GetNWInt("rdu_serial")
        local frame = transfer
        Derma_Query(RDU.Identity(recipient) .. "\nСумма " .. n .. " кр.   ·   Остаток " .. (balance-n) .. " кр.",
            "Подтвердить перевод", "Перевести", function()
                if not IsValid(frame) then return end
                frame:Close()
                RunConsoleCommand("rdu_transfer", tostring(id), tostring(n), revision)
            end, "Отмена")
    end
end
