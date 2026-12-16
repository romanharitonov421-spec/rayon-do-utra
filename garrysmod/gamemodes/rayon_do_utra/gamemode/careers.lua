-- IDs are persisted per service record. A profession never grants officer powers.
local jobs = {
    {name="Инженер", task="Баланс сети", field="Тихий ход или Ручной запуск", events={escort=true, repair=true}},
    {name="Медик", task="Очередь эвакуации", field="Потерянный сигнал", events={rescue=true}},
    {name="Разведчик", task="Чужой маяк", field="Обзор сектора или Помехи в эфире", events={survey=true, relay=true}},
    {name="Снабженец", task="Комплектация заказа", field="Срочная поставка или вылет через коридор", events={supply=true, corridor=true}},
    {name="Пилот", task="Курс шаттла", field="Успешный вылет любым маршрутом", events={platform=true, corridor=true}},
    {name="Командир", task="Распределение постов", field="Любая победа с вкладом двух игроков. Офицерских прав не даёт."}
}
local levels = {"Стажёр", "Специалист", "Эксперт", "Мастер"}
local thresholds = {2, 5, 9}
local bonus = {0, 10, 20, 35}

function RDU.CareerTitle(ply)
    local job = jobs[ply:GetNWInt("rdu_profession")]
    if not job then return "Выбрать специализацию" end
    return job.name .. " · " .. levels[ply:GetNWInt("rdu_skill") + 1]
end

function RDU.CareerBonus(ply)
    return bonus[ply:GetNWInt("rdu_skill")+1] or 0
end

if SERVER then
    util.AddNetworkString("rdu_career_state")
    local rand = math.random
    local function shuffle(list)
        for i=#list,2,-1 do
            local j = rand(i)
            list[i], list[j] = list[j], list[i]
        end
        return list
    end

    -- Generators return the correct choice first. Only shuffled labels go to the client.
    local drills = {}
    drills[1] = function(tier)
        local need, current = rand(6,15), rand(10,25)
        local load = tier > 1 and rand(2,5) or 0
        local prompt = string.format("Сейчас в сети %d ед. После подключения модуля потребители заберут %d. Выберите модуль, чтобы осталось ровно %d ед.", current, load, current+need-load)
        local choices = {}
        for i,delta in ipairs({0,1,-2,3}) do choices[i] = "Модуль +" .. (need+delta) end
        return prompt, choices
    end
    drills[2] = function(tier)
        local choices = {}
        local pods = shuffle({"А", "Б", "В", "Г"})
        local margin = rand(4,14)
        for i=1,4 do
            local travel = tier > 1 and rand(3,18) or 5
            choices[i] = string.format("Капсула %s   ·   Запас %d с   ·   Путь %d с", pods[i], travel+margin, travel)
            margin = margin + rand(2,5)
        end
        return "Выберите капсулу с наименьшим запасом времени после доставки. Вычтите время пути из запаса капсулы.", choices
    end
    drills[3] = function(tier)
        local calls = {}
        local ids = shuffle({"А","Б","В","Г"})
        for i=1,4 do
            local code = tostring(rand(1000,9999))
            local pos = rand(1,4)
            local changed = code:sub(1,pos-1) .. ((tonumber(code:sub(pos,pos))+1)%10) .. code:sub(pos+1)
            local suffix = tier > 1 and tostring(rand(10,99)) or ""
            calls[i] = "Канал " .. ids[i] .. "    " .. code .. suffix .. "   /   " .. (i==1 and changed or code) .. suffix
        end
        return "Сравните два перехвата каждого маяка. Отметьте единственный канал, где код изменился.", calls
    end
    drills[4] = function(tier)
        local n, a, b = rand(2,3+tier), rand(1,4), rand(1,4)
        local x, y = rand(0,n-1), rand(0,n-1)
        local cells, parts = n*a-x, n*b-y
        local choices = {}
        for i,d in ipairs({{0,0},{1,0},{0,1},{-1,1}}) do
            choices[i] = string.format("Ячейки %d   ·   Запчасти %d", cells+d[1], parts+d[2])
        end
        return string.format("Соберите %d комплектов. На каждый нужны ячейки (%d) и запчасти (%d). Уже упаковано %d яч. и %d зап. Что добавить без остатка?", n,a,b,x,y), choices
    end
    drills[5] = function(tier)
        local x,y = rand(10,20),rand(10,20)
        local route = {}
        local start = string.format("Старт (%d, %d). Вправо растёт X, вверх растёт Y. ", x,y)
        for i=1,2+tier do
            local step = rand(1,4) * (rand(2)==1 and -1 or 1)
            if i%2 == 1 then x=x+step else y=y+step end
            local direction = i%2 == 1 and (step>0 and "вправо" or "влево") or (step>0 and "вверх" or "вниз")
            route[i] = direction .. " " .. math.abs(step)
        end
        local choices = {}
        for i,d in ipairs({{0,0},{2,0},{0,-2},{-1,1}}) do choices[i] = string.format("Площадка (%d, %d)", x+d[1], y+d[2]) end
        return start .. table.concat(route,", ") .. ". Где посадка?", choices
    end
    drills[6] = function(tier)
        local tasks = shuffle({"ремонт сети","эвакуация","поиск маяка","поставка","рейс шаттла"})
        local roles = {["ремонт сети"]="Инженер", ["эвакуация"]="Медик", ["поиск маяка"]="Разведчик", ["поставка"]="Снабженец", ["рейс шаттла"]="Пилот"}
        local orders = {roles[tasks[1]],roles[tasks[2]],roles[tasks[3]],roles[tasks[4]]}
        local prompt = "Назначьте ответственных по порядку. " .. tasks[1] .. ", " .. tasks[2]
        local choices = {}
        if tier > 1 then prompt = prompt .. ", " .. tasks[3] end
        for i,p in ipairs({{1,2,3},{2,1,3},{1,3,2},{4,2,1}}) do
            choices[i] = orders[p[1]] .. " → " .. orders[p[2]] .. (tier > 1 and " → " .. orders[p[3]] or "")
        end
        return prompt, choices
    end

    local cases = {
        {
            {"Как запускается аварийная линия?", "Пульты по порядку", "Любой один пульт", "Калибровкой маяка", "Покупкой формы"},
            {"Что расходует ручной запуск?", "Запчасть", "Энергоячейку", "Личные кредиты", "Ничего"},
            {"Энергия в норме, ячеек нет. Сколько едет платформа?", "12 с", "9 с", "6 с", "15 с"}
        },
        {
            {"Куда доставляют разведчика в операции «Потерянный сигнал»?", "Станция возврата", "Щиток питания", "Склад", "Терминал вылета"},
            {"Сколько разведчиков можно нести одновременно?", "Одного", "Двух", "Трёх", "Всех сразу"},
            {"Игрок вышел с разведчиком. Где его снова искать?", "В секторе задания", "На складе", "На шаттле", "На станции возврата"}
        },
        {
            {"Сколько секунд нужно для калибровки маяка?", "8", "5", "10", "15"},
            {"Все отошли от маяка. Что с калибровкой?", "Пауза с сохранением", "Сброс до нуля", "Операция проиграна", "Продолжится сама"},
            {"Разведка в резерве, запчастей нет. На сколько отвлечётся дрон перехвата?", "25 с", "30 с", "10 с", "15 с"}
        },
        {
            {"Какой маршрут пополняет запчасти?", "Коридор", "Платформа", "Оба маршрута", "Ни один"},
            {"На складе 5 ячеек. Сколько станет после поставки трёх?", "6", "7", "8", "5"},
            {"Осталась одна запчасть, идёт ручной запуск. Как поступит терминал?", "Оставит её для задания", "Выдаст в долг", "Спишет две ячейки", "Отменит запуск"}
        },
        {
            {"Сколько ящиков требуется для вылета?", "Два", "Один", "Три", "Четыре"},
            {"Как подтвердить выбранную линию на щитке?", "Alt + E", "Только E", "R", "F4"},
            {"После старта платформы изменился запас энергии. Что с текущим рейсом?", "Сохранит время пути", "Ускорится", "Замедлится", "Вернётся на склад"}
        },
        {
            {"Какое звание последнее в автоматической цепочке?", "Сержант", "Капрал", "Старшина", "Лейтенант"},
            {"Какой приоритет у диспетчера при пустом складе и аварии?", "Срочная поставка", "Обзор сектора", "Ручной запуск", "Тихий ход"},
            {"Сколько кредитов за сутки может распределить один офицер в виде премий?", "300", "100", "150", "500"}
        }
    }

    return function(query)
        query([[CREATE TABLE IF NOT EXISTS rdu_training (
            serial INTEGER NOT NULL, job INTEGER NOT NULL, points INTEGER NOT NULL,
            skill INTEGER NOT NULL, PRIMARY KEY(serial,job)
        )]])

        local function sync(ply)
            local state = ply.rduTraining
            ply:SetNWInt("rdu_profession", state.active)
            ply:SetNWInt("rdu_skill", state.skills[state.active] or 0)
        end

        function RDU.LoadCareer(ply, id)
            if ply.rduTraining then return end
            local rows = query("SELECT * FROM rdu_training WHERE serial=" .. ply:GetNWInt("rdu_serial"))
            if rows == false then return end
            local state = {active=jobs[id] and id or 0, points={}, skills={}}
            for k=1,#jobs do state.points[k], state.skills[k] = 0,0 end
            for _, row in ipairs(rows or {}) do
                local k = tonumber(row.job)
                if jobs[k] then
                    state.points[k] = tonumber(row.points)
                    state.skills[k] = tonumber(row.skill)
                end
            end
            ply.rduTraining = state
            sync(ply)
        end

        local function progress(ply, id, points, skill)
            local state = ply.rduTraining
            local result = query(string.format([[INSERT OR REPLACE INTO rdu_training
                (serial,job,points,skill) VALUES (%d,%d,%d,%d)]],
                ply:GetNWInt("rdu_serial"), id, points, skill))
            if result == false then return false end
            state.points[id], state.skills[id] = points,skill
            sync(ply)
            return true
        end

        local function earn(ply, id, amount)
            local state = ply.rduTraining
            local goal = thresholds[state.skills[id]+1]
            if not goal or state.points[id] >= goal then return "Порог достигнут. Откройте экзамен в F2." end
            local points = math.min(goal, state.points[id]+amount)
            if not progress(ply,id,points,state.skills[id]) then return "Ошибка сохранения практики." end
            return jobs[id].name .. " · Практика " .. points .. "/" .. goal .. (points == goal and " · Экзамен открыт!" or "")
        end

        function RDU.RangePractice(ply)
            local state = ply.rduTraining
            if not state or state.active == 0 then return "Выберите профессию в академии." end
            if state.test then return "Сначала завершите попытку в академии." end
            if state.skills[state.active] == #thresholds then return "Вы уже мастер этой профессии." end
            return earn(ply,state.active,1)
        end

        function RDU.MarkContribution(team, ply)
            local account = ply:SteamID64()
            if team[account] == nil then team[account] = ply:GetNWInt("rdu_profession") end
        end

        function RDU.RewardTeam(team, route, event)
            local credited = {}
            for _, ply in ipairs(player.GetHumans()) do
                local id = team[ply:SteamID64()]
                if id ~= nil and RDU.CreditFlight(ply, route) then credited[#credited+1] = ply end
            end
            for _, ply in ipairs(credited) do
                local id = team[ply:SteamID64()]
                local job = jobs[id]
                if job and ply.rduTraining and ply.rduTraining.skills[id] < #thresholds and
                    (event == "field" or (job.events and job.events[event or route]) or (id==6 and #credited>=2)) then
                    ply:ChatPrint(earn(ply,id,2))
                end
            end
        end

        local function send(ply, message)
            local s = ply.rduTraining
            local test = s.test
            local view = {active=s.active, points=s.points, skills=s.skills, message=message}
            if test then
                view.step, view.total, view.exam = test.step, test.total, test.exam
                view.prompt, view.choices = test.prompt, test.choices
                view.deadline, view.ticket = test.deadline, test.ticket
            end
            net.Start("rdu_career_state")
            net.WriteTable(view)
            net.Send(ply)
        end

        local function nextStep(ply)
            local s = ply.rduTraining
            local test = s.test
            local tier = s.skills[s.active]+1
            local prompt, choices
            if test.exam and test.step+1 == test.total then
                local case = cases[s.active][tier]
                prompt, choices = case[1], {case[2],case[3],case[4],case[5]}
            else
                prompt, choices = drills[s.active](tier)
            end
            local correct = choices[1]
            test.prompt, test.choices = prompt, shuffle(choices)
            for i,v in ipairs(choices) do if v==correct then test.answer=i end end
            s.ticket = (s.ticket or 0) + 1
            test.ticket, test.step = s.ticket, test.step + 1
            send(ply)
        end

        concommand.Add("rdu_career", function(ply, _, args)
            if not IsValid(ply) or ply:IsBot() or not ply.rduTraining then return end
            local now, s = CurTime(), ply.rduTraining
            if (s.nextRequest or 0) > now then return end
            s.nextRequest = now + 0.15
            local verb = args[1]
            local id = s.active
            local test = s.test
            if test and now >= test.deadline then
                s.test = nil
                return send(ply, "Время вышло. Прогресс сохранён.")
            end
            if not verb then return send(ply) end
            if test then
                if verb == "cancel" then s.test=nil return send(ply,"Попытка отменена.") end
                if verb ~= "answer" or tonumber(args[2]) ~= test.ticket then return send(ply) end
                RDU.RecordActivity(ply)
                if tonumber(args[3]) ~= test.answer then
                    s.test = nil
                    return send(ply, "Ошибка. Верный ответ — " .. test.choices[test.answer])
                end
                if test.step < test.total then return nextStep(ply) end
                s.test = nil
                if not test.exam then return send(ply, earn(ply,id,1)) end
                local skill = s.skills[id]+1
                if not progress(ply,id,s.points[id],skill) then return send(ply,"Ошибка сохранения экзамена.") end
                return send(ply, "Экзамен сдан! " .. RDU.CareerTitle(ply))
            end
            if verb == "select" then
                local new = tonumber(args[2])
                if not jobs[new] then return end
                local ok = query(string.format("UPDATE rdu_service SET profession=%d WHERE serial=%d", new, ply:GetNWInt("rdu_serial")))
                if ok == false then return send(ply, "Ошибка сохранения выбора.") end
                s.active = new
                sync(ply)
                return send(ply,"Профессия выбрана. Прогресс других профессий сохранён.")
            end
            if id == 0 or (verb ~= "practice" and verb ~= "exam") then return send(ply) end
            local goal = thresholds[s.skills[id]+1]
            if not goal then return send(ply, "Достигнут высший уровень.") end
            local exam = verb == "exam"
            if exam ~= (s.points[id]>=goal) then return send(ply,"Сверьте доступный этап.") end
            s.test = {step=0, exam=exam, total=exam and 3+s.skills[id] or 2, deadline=now+(exam and 60 or 90)}
            nextStep(ply)
        end)
    end
end

local frame
net.Receive("rdu_career_state", function()
    local state = net.ReadTable()
    if IsValid(frame) then frame:Remove() end
    frame = vgui.Create("DFrame")
    frame:SetTitle("F2    /    Академия гарнизона")
    frame:SetSize(math.min(ScrW()-20, 680), math.min(ScrH()-20, 610))
    frame:Center()
    frame:MakePopup()
    local scroll = vgui.Create("DScrollPanel", frame)
    scroll:Dock(FILL)
    local function line(text, highlight)
        local w = scroll:Add("DLabel")
        w:Dock(TOP)
        w:DockMargin(14,9,14,2)
        w:SetFont("RDU_Text")
        w:SetTextColor(highlight and Color(115,224,244) or color_white)
        w:SetWrap(true)
        w:SetAutoStretchVertical(true)
        w:SetText(text)
        return w
    end
    local function button(text, verb, a, b)
        local w = scroll:Add("DButton")
        w:Dock(TOP)
        w:DockMargin(14,5,14,0)
        w:SetTall(34)
        w:SetFont("RDU_Text")
        w:SetText(text)
        w.DoClick = function()
            RunConsoleCommand("rdu_career",verb,tostring(a or ""),tostring(b or ""))
        end
        return w
    end
    local id = state.active
    local job = jobs[id]
    if state.step then
        local mode = state.exam and "Экзамен" or "Практика"
        line(job.name .. "   /   " .. job.task, true)
        local time = line("")
        local tick = frame.Think
        frame.Think = function(self)
            tick(self)
            local left = math.max(0, math.ceil(state.deadline-CurTime()))
            if self.seconds == left then return end
            self.seconds = left
            time:SetText(string.format("%s    %d / %d     •     Осталось %d с",mode,state.step,state.total,left))
            if left == 0 then RunConsoleCommand("rdu_career") end
        end
        line(state.prompt, true)
        for i,text in ipairs(state.choices) do button(text,"answer",state.ticket,i) end
        line("Нужны все верные ответы подряд. При ошибке можно начать заново.")
        button("Прервать попытку","cancel")
        return
    end
    if state.message then line(state.message,true) end
    if job then
        local skill = state.skills[id]
        local goal = thresholds[skill+1]
        line(job.name .. "   /   " .. levels[skill+1] .. "   /   +" .. bonus[skill+1] .. " кр. к окладу",true)
        line("Рейс 17 · Найдите штаб по указателю и нажмите E. Полевой инструмент выдаётся на месте.")
        line("Полевое задание (+2 за вклад в победу) · " .. job.field)
        if goal then
            local exam = state.points[id] >= goal
            line(string.format("Практика %d/%d   ·   Далее %s, +%d кр. к окладу",state.points[id],goal,levels[skill+2],bonus[skill+2]))
            if exam then
                button("Экзамен · " .. job.task .. " · " .. (3+skill) .. (skill==2 and " этапов за 60 с" or " этапа за 60 с"),"exam")
            else
                button("Практика · " .. job.task .. " · 2 этапа за 90 с (+1)","practice")
            end
        else
            line("Квалификация подтверждена на всех уровнях.")
        end
    else
        line("Выберите профессию. У каждой своя практика, экзамены и надбавка.",true)
    end
    line("Специализации    /    К окладу идёт только активная надбавка.",true)
    for i, entry in ipairs(jobs) do
        local text = entry.name .. "   ·   " .. levels[state.skills[i]+1] .. "   /   " .. entry.task
        local nextGoal = thresholds[state.skills[i]+1]
        if nextGoal then text = text .. "  (" .. state.points[i] .. "/" .. nextGoal .. ")" end
        button(text,"select",i):SetEnabled(i~=id)
    end
    line("Пороги экзаменов — 2, 5 и 9 очков. Смена бесплатна. Звания и полномочия сохраняются.")
end)
