extends RefCounted

# Test endpoint for the Phoenix host. No authority for movement or game rules.
var server := StreamPeerTCP.new()
var pid := -1
var port := 24883
var boot := 0
var frame : Dictionary = {}
var problem := ""
var last_attempt := -500
var inbox := PackedByteArray()
var identity := ""
var exported := OS.has_feature("template")
var local := ""
var last_in := 0
var last_out := 0
var private_game := false
var started := false
var has_hello := false

func read_file(path: String) -> String:
    if FileAccess.file_exists(path):
        return FileAccess.get_file_as_string(path).strip_edges()
    return ""

func start(root: String, args: PackedStringArray) -> void:
    local = root.path_join("Saved/PhoenixHost")
    private_game = "--qa" in args
    if private_game:
        port = 24938
        local = ProjectSettings.globalize_path("user://Run-"+str(OS.get_process_id())+"-"+str(int(Time.get_unix_time_from_system())))
    var host = root.path_join("Runtime/PhoenixHost.dll")
    if not FileAccess.file_exists(host):
        problem = "Не найден Runtime/PhoenixHost.dll"
        return
    var dotnet = OS.get_environment("PHOENIX_DOTNET")
    if dotnet == "":
        dotnet = root.path_join("dotnet/dotnet" + (".exe" if OS.get_name()=="Windows" else ""))
        if not FileAccess.file_exists(dotnet):
            dotnet = "dotnet"
    if "--guest" in args:
        var file = root.path_join("Saved/Guest.key")
        DirAccess.make_dir_recursive_absolute(file.get_base_dir())
        identity = read_file(file)
        if identity.is_empty():
            identity = Crypto.new().generate_random_bytes(16).hex_encode()
            var output = FileAccess.open(file,FileAccess.WRITE)
            if output == null:
                problem = "Нельзя записать ключ гостя"
                return
            output.store_string(identity)
            output.close()
    else:
        pid = OS.create_process(dotnet,[host,"--data",local,"--port",str(port),"--parent",str(OS.get_process_id())])
        if pid<0:
            problem = "Нет .NET 8 или новее. Используйте запуск из комплекта."
            return
    boot=Time.get_ticks_msec()
    started=true

func push(data: Dictionary) -> void:
    if not problem.is_empty() or server.get_status()!=StreamPeerTCP.STATUS_CONNECTED:
        return
    var line=(JSON.stringify(data)+"\n").to_utf8_buffer()
    if line.size()>2048 or server.put_data(line)!=OK:
        problem="Сервер отклонил команду"
        return
    last_out=Time.get_ticks_msec()

func order(operation: String, index: int=0, value: String="", token: int=0) -> void:
    push({"op":operation,"index":index,"value":value.left(80),"token":token})

func move(f:float,r:float,yaw:float,pitch:float,keys:int) -> void:
    push({"op":"move","f":f,"r":r,"yaw":yaw,"pitch":pitch,"keys":keys})

func poll() -> bool:
    if not started or problem!="":return false
    var now=Time.get_ticks_msec()
    server.poll()
    if pid>0 and not has_hello and not OS.is_process_running(pid):
        problem="Хост завершил работу. Проверьте порт, .NET и сохранения."
        return false
    if frame.is_empty() and now-boot>25000 and not has_hello:
        problem="Соединение с локальной службой не установлено"
        return false
    if server.get_status()!=StreamPeerTCP.STATUS_CONNECTED:
        if has_hello:
            problem="Связь потеряна"
            return false
        if now-last_attempt<450 or server.get_status()==StreamPeerTCP.STATUS_CONNECTING:
            return false
        if pid>0 and read_file(local.path_join("online.pid"))!=str(pid):return false
        if pid>0:identity=read_file(local.path_join("commander.key"))
        if identity.length()!=32:return false
        server.disconnect_from_host()
        server.connect_to_host("127.0.0.1",port)
        last_attempt=now
        return false
    if not has_hello:
        server.set_no_delay(true)
        order("hello",1,identity)
        has_hello=true
        last_in=now
    elif now-last_out>2000:order("ping")
    if now-last_in>15000 and server.get_available_bytes()==0:
        problem="Время ответа сервера истекло"
        return false
    var n=server.get_available_bytes()
    if n==0:return false
    var data=server.get_data(mini(n,524288))
    if data[0]!=OK:
        problem="Не удалось прочитать ответ"
        return false
    inbox.append_array(data[1])
    var end=inbox.rfind(10)
    if end<0:
        if inbox.size()>262144:problem="Ошибка пакета"
        return false
    var prev=inbox.rfind(10,end-1)
    var raw=JSON.parse_string(inbox.slice(prev+1,end).get_string_from_utf8())
    inbox=inbox.slice(end+1)
    if not raw is Dictionary or raw.get("openings",[]).size()!=117 or not raw.has("feet"):
        problem="Проверьте версию протокола"
        return false
    frame=raw
    last_in=now
    return true

func stop() -> void:
    server.disconnect_from_host()
