-- One shared state for the server. Only completed missions and flight outcomes
-- change it. Player count, elapsed wall time and map resets do not.
local systems = {"escort", "relay", "rescue"}
local names = {escort = "Энергия", relay = "Связь", rescue = "Разведка"}
local labels = {[-1] = "авария", [0] = "норма", [1] = "резерв"}
local values = {escort = 0, relay = 0, rescue = 0}
local previous = ""

local function level(key)
    if CLIENT then return GetGlobalInt("rdu_base_" .. key, 0) end
    return values[key]
end

function RDU.PlatformTime()
    return RDU.travelTime - 3 * level("escort")
end

function RDU.DutyDelay()
    return 45 - 15 * level("relay")
end

function RDU.DistractionTime()
    return 20 + 10 * level("rescue")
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
    local reserves = 0
    for _, key in ipairs(systems) do
        if level(key) < 0 then return "Приоритет — восстановление системы «" .. names[key] .. "»." end
        if level(key) == 1 then reserves = reserves + 1 end
    end
    if reserves == #systems then return "Все резервы готовы. Доступен «Обзор сектора»." end
    return "До открытия «Обзора сектора» соберите резервы: " .. reserves .. " / 3."
end

if CLIENT then return end

local function publish(note)
    for _, key in ipairs(systems) do
        SetGlobalInt("rdu_base_" .. key, values[key])
    end
    SetGlobalString("rdu_base_note", note)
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
    local rows = execute("SELECT * FROM rdu_garrison WHERE id=1")
    if not rows then return publish("Гарнизон заступил на дежурство.") end
    local row = rows[1]
    for _, key in ipairs(systems) do
        local value = tonumber(row[key])
        values[key] = labels[value] and value or 0
    end
    previous = row.previous
    publish(row.note)
end

local function save(note)
    local ok = execute(string.format([[INSERT OR REPLACE INTO rdu_garrison
        (id, escort, relay, rescue, previous, note) VALUES (1,%d,%d,%d,%s,%s)]],
        values.escort, values.relay, values.rescue, sql.SQLStr(previous), sql.SQLStr(note)))
    if ok == false then note = note .. " Ошибка записи в базу." end
    publish(note)
    PrintMessage(HUD_PRINTTALK, "[Гарнизон] " .. note)
end

function RDU.NextDuty()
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

function RDU.ResolveDuty(key, focus, won)
    previous = key
    if key == "survey" then
        if won then
            save("Обзор сектора завершён. Гарнизон продолжает дежурство.")
        else
            save("Маяки погасли. " .. change("rescue", -1))
        end
    elseif key == "repair" then
        if won then
            save("Ручной запуск завершён. " .. change(focus, 1))
        else
            local message = "Перезапуск сорван. Следом — профильное задание."
            for _, other in ipairs(systems) do
                if values[other] == 1 then
                    message = message .. " Израсходован резерв. " .. change(other, -1)
                    break
                end
            end
            save(message)
        end
    else
        save(change(focus, won and 1 or -1))
    end
end

function RDU.ResolveFlight(route, won)
    -- Emergency repairs are reserved for duty crews. Cargo replenishes normal lines.
    if not won then
        if values.escort == 1 then save("Шаттл задержан. " .. change("escort", -1)) end
        return
    end
    local key = route == "platform" and "escort" or "rescue"
    if values[key] == 0 then save("Груз доставлен. " .. change(key, 1)) end
end

load()
