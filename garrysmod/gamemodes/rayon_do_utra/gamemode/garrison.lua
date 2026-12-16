-- Shared by missions, cargo flights and approved depot issues.
local systems = {"escort", "relay", "rescue"}
local names = {escort = "Энергия", relay = "Связь", rescue = "Разведка"}
local labels = {[-1] = "авария", [0] = "норма", [1] = "резерв"}
local values = {escort = 0, relay = 0, rescue = 0}
local previous = ""
local capacity = 6
local stock = {cells = 3, parts = 3}
local resources = {cells = "Энергоячейки", parts = "Запчасти"}
local costs = {escort = "cells", relay = "cells", survey = "cells", rescue = "parts", repair = "parts"}

local function amount(key)
    if CLIENT then return GetGlobalInt("rdu_stock_" .. key, 3) end
    return stock[key]
end

local function shortage()
    return amount("cells") == 0 or amount("parts") == 0
end

function RDU.StockSummary()
    return string.format("Склад   ·   Энергоячейки %d/%d   ·   Запчасти %d/%d",
        amount("cells"), capacity, amount("parts"), capacity)
end

function RDU.DutyCost(key)
    if key == "supply" then return "Бесплатно. За партию до +3 каждого ресурса." end
    if costs[key] then return resources[costs[key]] .. " −1 при победе или тайм-ауте." end
    return ""
end

local function level(key)
    if CLIENT then return GetGlobalInt("rdu_base_" .. key, 0) end
    return values[key]
end

local auxiliary = 0
function RDU.AuxRemaining()
    return math.max(0, math.ceil((CLIENT and GetGlobalFloat("rdu_aux_until",0) or auxiliary) - CurTime()))
end

function RDU.PlatformTime()
    if RDU.AuxRemaining()>0 then return RDU.travelTime - 3 * math.max(0,level("escort")) end
    return RDU.travelTime - 3 * level("escort") + (amount("cells") == 0 and 3 or 0)
end

function RDU.DutyDelay()
    return 45 - 15 * level("relay")
end

function RDU.DistractionTime()
    return 20 + 10 * level("rescue") - (amount("parts") == 0 and 5 or 0)
end

function RDU.BaseSummary()
    local lines = {}
    for _, key in ipairs(systems) do
        lines[#lines+1] = names[key] .. ": " .. labels[level(key)]
    end
    return table.concat(lines, "   ·   ")
end

function RDU.BaseEffects()
    return string.format("Платформа: %d с   ·   Перерыв: %d с   ·   Отвлечение: %d с",
        RDU.PlatformTime(), RDU.DutyDelay(), RDU.DistractionTime())
end

function RDU.SystemName(key)
    return names[key]
end

function RDU.Priority()
    if shortage() then return "Склад требует пополнения. Приоритет — «Срочная поставка»." end
    local reserves = 0
    for _, key in ipairs(systems) do
        if level(key) < 0 then return "Приоритет — восстановление системы «" .. names[key] .. "»." end
        if level(key) == 1 then reserves = reserves + 1 end
    end
    if reserves == #systems then return "Все резервы готовы. Доступен «Обзор сектора»." end
    return "До открытия «Обзора сектора» соберите резервы: " .. reserves .. " / 3."
end

if CLIENT then return end

local shelves = {}
local function refreshShelves()
    for key, shelf in pairs(shelves) do
        if IsValid(shelf.sign) then
            shelf.sign:SetNWString("rdu_label", resources[key] .. "  " .. stock[key] .. "/" .. capacity)
        end
        for i, box in ipairs(shelf) do
            if IsValid(box) then box:SetNoDraw(i > stock[key]) end
        end
    end
end

function RDU.BuildShelves(prop, models, colors)
    for key in pairs(stock) do
        local side = key == "cells" and 1 or -1
        local tint = key == "cells" and colors.cyan or colors.amber
        local center = Vector(-900, side * 200, 0)
        local shelf = {sign = prop(models.plate, center, "", tint)}
        shelf.sign:SetNWBool("rdu_shelf", true)
        shelves[key] = shelf
        for i=1,capacity do
            local offset = Vector(-32 + 44 * math.floor((i-1)/3), ((i-1)%3 - 1)*44, 24)
            shelf[i] = prop(models.box, center + offset, nil, tint)
        end
    end
    refreshShelves()
end

local function publish(note)
    refreshShelves()
    for _, key in ipairs(systems) do
        SetGlobalInt("rdu_base_" .. key, values[key])
    end
    for key, count in pairs(stock) do
        SetGlobalInt("rdu_stock_" .. key, count)
    end
    SetGlobalString("rdu_base_note", note)
    if RDU.BaseStock then RDU.BaseStock() end
end

local function execute(statement)
    local result = sql.Query(statement)
    if result == false then
        ErrorNoHalt("[RDU] Garrison: " .. sql.LastError() .. "\n")
    end
    return result
end

local function load()
    execute([[CREATE TABLE IF NOT EXISTS rdu_garrison (
        id INTEGER PRIMARY KEY CHECK(id=1), escort INTEGER NOT NULL,
        relay INTEGER NOT NULL, rescue INTEGER NOT NULL, previous TEXT NOT NULL,
        note TEXT NOT NULL
    )]])
    -- Existing 0.4.1 rows receive initial stock once, including on an empty table.
    local columns = {}
    for _, column in ipairs(execute("PRAGMA table_info(rdu_garrison)") or {}) do
        columns[column.name] = true
    end
    for key in pairs(stock) do
        if not columns[key] then
            execute("ALTER TABLE rdu_garrison ADD COLUMN " .. key .. " INTEGER NOT NULL DEFAULT 3")
        end
    end
    local rows = execute("SELECT * FROM rdu_garrison WHERE id=1")
    if not rows then return publish("Гарнизон заступил на дежурство.") end
    local row = rows[1]
    for _, key in ipairs(systems) do
        local value = tonumber(row[key])
        values[key] = labels[value] and value or 0
    end
    for key in pairs(stock) do
        stock[key] = math.Clamp(tonumber(row[key]) or 3, 0, capacity)
    end
    previous = row.previous
    publish(row.note)
end

local function save(note, requireWrite)
    local ok = execute(string.format([[INSERT OR REPLACE INTO rdu_garrison
        (id, escort, relay, rescue, previous, note, cells, parts) VALUES (1,%d,%d,%d,%s,%s,%d,%d)]],
        values.escort, values.relay, values.rescue, sql.SQLStr(previous), sql.SQLStr(note), stock.cells, stock.parts))
    if ok == false and requireWrite then return false end
    if ok == false then note = note .. " Ошибка записи в базу." end
    publish(note)
    PrintMessage(HUD_PRINTTALK, "[Гарнизон] " .. note)
    return ok ~= false
end

local order
function RDU.OrderDuty(key)
    if level("relay") < 0 then return "Связь недоступна. Диспетчер работает автономно." end
    if order then return "Приказ уже ожидает исполнения." end
    if not names[key] then return end
    order = key
    SetGlobalString("rdu_order",key)
    PrintMessage(HUD_PRINTTALK,"[Штаб] Приоритет следующего штатного задания — " .. names[key])
end

function RDU.NextDuty()
    if shortage() then return "supply" end
    local weakest, candidates = 2, {}
    for _, key in ipairs(systems) do
        if values[key] < weakest then
            weakest = values[key]
            candidates = {key}
        elseif values[key] == weakest then
            candidates[#candidates+1] = key
        end
    end
    if #candidates > 1 then
        for i, key in ipairs(candidates) do
            if key == previous then
                table.remove(candidates, i)
                break
            end
        end
    end
    local focus = candidates[math.random(#candidates)]
    if weakest == -1 then
        if previous ~= "repair" then return "repair", focus end
        return focus, focus
    end
    if order and order ~= previous and values.relay >= 0 then
        local key = order
        order = nil
        SetGlobalString("rdu_order","")
        return key,key
    end
    if weakest == 1 and previous ~= "survey" then return "survey", focus end

    -- Prefer the weakest line, but never repeat the same regular assignment.
    if focus ~= previous then return focus, focus end
    local alternatives = {}
    for _, key in ipairs(systems) do
        if key ~= previous then alternatives[#alternatives+1] = key end
    end
    local key = alternatives[math.random(#alternatives)]
    return key, key
end

local function change(key, amount)
    local old = values[key]
    values[key] = math.Clamp(old + amount, -1, 1)
    if old == values[key] then return names[key] .. ": " .. labels[old] .. "." end
    return names[key] .. ": " .. labels[old] .. " → " .. labels[values[key]]
end

local function adjust(key, delta)
    local before = stock[key]
    stock[key] = math.Clamp(before + delta, 0, capacity)
    local diff = stock[key] - before
    if diff == 0 and delta < 0 then return resources[key] .. ": нет запасов" end
    if diff == 0 then return resources[key] .. ": склад заполнен" end
    return string.format("%s %+d", resources[key], diff)
end

function RDU.StartAuxiliary()
    if RDU.AuxRemaining()>0 then return "Резервный генератор уже работает." end
    if values.escort >= 0 and stock.cells > 0 then return "Основная линия исправна." end
    local reserved = costs[GetGlobalString("rdu_job")] == "parts" and 1 or 0
    if stock.parts <= reserved then return "Нет свободных запчастей." end
    if not save("Резервное питание на 120 с · " .. adjust("parts",-1), true) then
        stock.parts = stock.parts+1
        return "Не удалось сохранить расход. Запуск отменён."
    end
    auxiliary = CurTime()+120
    SetGlobalFloat("rdu_aux_until",auxiliary)
    return "Питание восстановлено на 120 с. Нужен ремонт основной линии."
end

function RDU.IssueBlock(key)
    if values[key] ~= 0 then return "Для выдачи нужна система в норме. Аварии устраняет дежурная группа." end
    local resource = costs[key]
    if stock[resource] == 0 then return "Ресурс закончился. Нужна поставка." end
    if stock[resource] == 1 and costs[GetGlobalString("rdu_job")] == resource then
        return "Последняя единица нужна текущему заданию."
    end
end

function RDU.IssueStock(key, unit, id)
    local reason = RDU.IssueBlock(key)
    if reason then return reason end
    local resource = costs[key]
    local message = "№" .. id .. " · " .. unit .. " · " .. adjust(resource, -1) .. " · " .. change(key, 1)
    if not save(message, true) then
        values[key] = 0
        stock[resource] = stock[resource] + 1
        return "Ошибка сохранения. Выдача отменена."
    end
end

function RDU.ResolveDuty(key, focus, won)
    previous = key
    if key == "supply" then
        if not won then return save("Поставка сорвана. Остатки на складе сохранены.") end
        return save("Поставка принята. " .. adjust("cells", 3) .. " · " .. adjust("parts", 3))
    end
    -- The depot protects the last unit while this job is running.
    local expense = adjust(costs[key], -1)
    local message
    if key == "survey" then
        message = won and "Обзор сектора завершён." or "Маяки погасли. " .. change("rescue", -1)
    elseif key == "repair" and not won then
        message = "Перезапуск сорван."
        for _, other in ipairs(systems) do
            if values[other] == 1 then
                message = message .. " Израсходован резерв. " .. change(other, -1)
                break
            end
        end
    else
        message = change(focus, won and 1 or -1)
    end
    save(message .. " · " .. expense)
end

function RDU.FieldDelivery(resource)
    if not resource then resource = stock.cells <= stock.parts and "cells" or "parts" end
    save("Рейс 17 завершён. " .. adjust(resource, 1))
end

function RDU.ResolveFlight(route, won)
    -- Emergency repairs are reserved for duty crews. Cargo replenishes normal lines.
    if not won then
        if values.escort == 1 then save("Шаттл задержан. " .. change("escort", -1)) end
        return
    end
    local key = route == "platform" and "escort" or "rescue"
    local resource = route == "platform" and "cells" or "parts"
    local note = "Груз доставлен. " .. adjust(resource, 3)
    if values[key] == 0 then note = note .. " · " .. change(key, 1) end
    save(note)
end

load()
