#include "DeckLink.h"
#include "Common/TcpSocketBuilder.h"
#include "Dom/JsonObject.h"
#include "HAL/FileManager.h"
#include "HAL/PlatformMisc.h"
#include "Misc/CommandLine.h"
#include "Misc/Guid.h"
#include "Policies/CondensedJsonPrintPolicy.h"
#include "SocketSubsystem.h"
#include "Sockets.h"
#include "IPAddress.h"

namespace
{
bool ReadKey(const FString& Path,FString& Key)
{
    if (!FFileHelper::LoadFileToString(Key,*Path)) return false;
    Key.TrimStartAndEndInline();
    FGuid Check;
    return FGuid::ParseExact(Key,EGuidFormats::Digits,Check);
}

bool WouldBlock(ISocketSubsystem* Network)
{
    const ESocketErrors Result=Network->GetLastErrorCode();
    return Result==SE_EWOULDBLOCK || Result==SE_EINPROGRESS || Result==SE_EALREADY;
}
}

FDeckLink::~FDeckLink()
{
    Stop();
}

void FDeckLink::Stop()
{
    CloseSocket();
    if (Process.IsValid())
    {
        FPlatformProcess::CloseProc(Process);
        Process=FProcHandle();
    }
}

void FDeckLink::CloseSocket()
{
    if (!Socket) return;
    Socket->Close();
    Network->DestroySocket(Socket);
    Socket=nullptr;
}

void FDeckLink::Start()
{
    using namespace Deck;
    Started=LastPacket=FPlatformTime::Seconds();
    Network=ISocketSubsystem::Get(PLATFORM_SOCKETSUBSYSTEM);
    const TCHAR* Args=FCommandLine::Get();
    const bool bExternal=FParse::Value(Args,TEXT("PhoenixServer="),Address);
    if (!bExternal) Address=TEXT("127.0.0.1");
    FParse::Value(Args,TEXT("PhoenixPort="),Port);
    const bool bLoopback=Address==TEXT("127.0.0.1");
    bLocalOwner=bLoopback && !FParse::Param(Args,TEXT("PhoenixGuest"));
    if (!Network || Port<1 || Port>65535)
    {
        Error=TEXT("Проверьте адрес и порт сервера.");
        return;
    }
    const FString Folder=FPaths::ConvertRelativePathToFull(FPaths::ProjectSavedDir());
    HostDir=Folder / TEXT("PhoenixHost");
    if (FParse::Param(Args,TEXT("PhoenixSmoke")))
    {
        if (bExternal || !bLocalOwner || FParse::Param(Args,TEXT("PhoenixLAN")))
        {
            Error=TEXT("Автопроверка доступна только локально.");
            return;
        }
        HostDir=Folder / TEXT("PhoenixQA") / FGuid::NewGuid().ToString(EGuidFormats::Digits);
        Port=24908;
    }
    IFileManager::Get().MakeDirectory(*Folder,true);
    if (!bLocalOwner)
    {
        const FString IdFile=Folder / TEXT("Guest.key");
        if (!IFileManager::Get().FileExists(*IdFile))
        {
            Identity=FGuid::NewGuid().ToString(EGuidFormats::Digits).ToLower();
            FFileHelper::SaveStringToFile(Identity,*IdFile,FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM);
        }
        if (!ReadKey(IdFile,Identity))
        {
            Error=TEXT("Невозможно прочитать локальный ключ Guest.key.");
            return;
        }
        if (!bLoopback && !ReadKey(Folder / TEXT("Join.key"),Invitation))
        {
            Error=TEXT("Поместите приглашение в Saved/Join.key.");
            return;
        }
    }
    if (!bExternal)
    {
        const FString Home=FPaths::ConvertRelativePathToFull(FPaths::ProjectDir());
        const FString Host=Home / TEXT("Runtime/PhoenixHost.dll");
        if (!IFileManager::Get().FileExists(*Host))
        {
            Error=TEXT("Нет Runtime/PhoenixHost.dll. Запустите 01-PLAY.cmd из сборки.");
            return;
        }
        FString Dotnet=FPlatformMisc::GetEnvironmentVariable(TEXT("PHOENIX_DOTNET"));
        if (Dotnet.IsEmpty())
        {
            TArray<FString> Tools;
#if PLATFORM_WINDOWS
            const TCHAR* Exe=TEXT("dotnet.exe");
#else
            const TCHAR* Exe=TEXT("dotnet");
#endif
            const FString Bundled=FPaths::EngineDir() / TEXT("Binaries/ThirdParty/DotNet");
            IFileManager::Get().FindFilesRecursive(Tools,*Bundled,Exe,true,false);
            Tools.Sort();
            if (!Tools.IsEmpty()) Dotnet=FPaths::ConvertRelativePathToFull(Tools.Last());
        }
        if (Dotnet.IsEmpty())
        {
            Error=TEXT("Не найден .NET. Используйте запуск из комплекта.");
            return;
        }
        const uint32 Owner=FPlatformProcess::GetCurrentProcessId();
        FString Options=FString::Printf(TEXT("\"%s\" --data \"%s\" --parent %u --port %d"),*Host,*HostDir,Owner,Port);
        if (FParse::Param(Args,TEXT("PhoenixLAN"))) Options+=TEXT(" --lan");
        Process=FPlatformProcess::CreateProc(*Dotnet,*Options,false,true,true,&ServerPid,0,*Home,nullptr);
        if (!Process.IsValid()) Error=TEXT("Не удалось запустить сервер правил.");
    }
    Progress=TEXT("Подключение к гарнизону");
}

void FDeckLink::Open()
{
    const double Now=FPlatformTime::Seconds();
    if (Now-Started>18)
    {
        Error=TEXT("Сервер не ответил. Проверьте запуск хоста, адрес и порт 24883.");
        return;
    }
    if (Now-Attempt<.35) return;
    Attempt=Now;
    if (Process.IsValid())
    {
        FString Pid;
        if (!FPlatformProcess::IsProcRunning(Process))
        {
            Error=TEXT("Хост завершил работу. Проверьте .NET, порт и файлы сохранений.");
            return;
        }
        if (!FFileHelper::LoadFileToString(Pid,*(HostDir / TEXT("online.pid"))) ||
            Pid.TrimStartAndEnd()!=FString::FromInt(static_cast<int32>(ServerPid))) return;
    }
    if (bLocalOwner && !ReadKey(HostDir / TEXT("commander.key"),Identity)) return;
    TSharedRef<FInternetAddr> Remote=Network->CreateInternetAddr();
    bool bAddressValid=false;
    Remote->SetIp(*Address,bAddressValid);
    Remote->SetPort(Port);
    if (!bAddressValid)
    {
        Error=TEXT("Укажите IPv4 сервера.");
        return;
    }
    Socket=FTcpSocketBuilder(TEXT("Phoenix Session")).AsNonBlocking().WithReceiveBufferSize(512*1024);
    if (!Socket)
    {
        Error=TEXT("Не удалось создать клиентское соединение.");
        return;
    }
    Socket->SetNoDelay(true);
    if (!Socket->Connect(*Remote) && !WouldBlock(Network))CloseSocket();
}

void FDeckLink::Queue(const Deck::Row& Data)
{
    if (!Socket || !Error.IsEmpty())return;
    FString String;
    const auto Writer=TJsonWriterFactory<TCHAR,TCondensedJsonPrintPolicy<TCHAR>>::Create(&String);
    if (!FJsonSerializer::Serialize(Data.ToSharedRef(),Writer))
    {
        Error=TEXT("Не удалось записать команду.");
        return;
    }
    FTCHARToUTF8 Utf8(*String);
    if (Outbox.Num()+Utf8.Length()>65535)
    {
        Error=TEXT("Переполнение очереди команд.");
        return;
    }
    Outbox.Append(reinterpret_cast<const uint8*>(Utf8.Get()),Utf8.Length());
    Outbox.Add(10);
}

void FDeckLink::Order(const FString& Op,int32 Index,const FString& Value,int32 Token)
{
    if (!Ready())return;
    auto Cmd=MakeShared<FJsonObject>();
    Cmd->SetStringField(TEXT("op"),Op);
    Cmd->SetNumberField(TEXT("index"),Index);
    Cmd->SetNumberField(TEXT("token"),Token);
    Cmd->SetStringField(TEXT("value"),Value.Left(80));
    Queue(Cmd);
}

void FDeckLink::Move(float Forward,float Strafe,float Heading,float Pitch,int32 Buttons)
{
    if (!Ready())return;
    auto Cmd=MakeShared<FJsonObject>();
    Cmd->SetStringField(TEXT("op"),TEXT("move"));
    Cmd->SetNumberField(TEXT("f"),Forward);
    Cmd->SetNumberField(TEXT("r"),Strafe);
    Cmd->SetNumberField(TEXT("yaw"),Heading);
    Cmd->SetNumberField(TEXT("pitch"),Pitch);
    Cmd->SetNumberField(TEXT("keys"),Buttons);
    Queue(Cmd);
}

void FDeckLink::Drain()
{
    uint32 Available=0;
    for (int32 Runs=0;Runs<12 && Socket->HasPendingData(Available);++Runs)
    {
        uint8 Chunk[16384];
        int32 Received=0;
        if (!Socket->Recv(Chunk,static_cast<int32>(FMath::Min(Available,16384u)),Received) || Received<=0) break;
        bool bOK=Inbox.Feed(Chunk,static_cast<std::size_t>(Received),[this](const uint8* Data,int Len)
        {
            FUTF8ToTCHAR In(reinterpret_cast<const ANSICHAR*>(Data),Len);
            auto Frame=Deck::Parse(FString(In.Length(),In.Get()));
            if (!Frame || !Deck::Object(Frame,TEXT("feet")) ||
                Deck::List(Frame,TEXT("openings")).Num()!=PhoenixProtocol::DoorCount ||
                !Frame->HasTypedField<EJson::Array>(TEXT("visible"))) return false;
            State=Frame;
            LastPacket=FPlatformTime::Seconds();
            return true;
        });
        if (!bOK)
        {
            Error=TEXT("Повреждён кадр или версии сервера и корабля не совпадают.");
            return;
        }
    }
}

void FDeckLink::Tick()
{
    if (!Error.IsEmpty())return;
    if (!Socket){Open();return;}
    const double Now=FPlatformTime::Seconds();
    if (Socket->GetConnectionState()!=SCS_Connected)
    {
        if (bHello)Error=TEXT("Соединение прервано. Проверьте приглашение и профиль.");
        else if (Now-Attempt>.65)CloseSocket();
        return;
    }
    if (!bHello)
    {
        auto Login=MakeShared<FJsonObject>();
        Login->SetStringField(TEXT("op"),TEXT("hello"));
        Login->SetNumberField(TEXT("index"),PhoenixProtocol::Version);
        Login->SetStringField(TEXT("value"),Identity);
        Login->SetStringField(TEXT("invite"),Invitation);
        Queue(Login);
        bHello=true;
        LastPacket=Now;
    }
    Drain();
    if (!Error.IsEmpty())return;
    if (Now-LastPacket>15)
    {
        Error=TEXT("Нет ответа гарнизона. Проверьте сервер и версию проекта.");
        return;
    }
    if (Ready() && Now-LastWrite>2)Order(TEXT("ping"));
    if (!Outbox.IsEmpty())
    {
        int32 Sent=0;
        if (Socket->Send(Outbox.GetData(),Outbox.Num(),Sent))
        {
            Outbox.RemoveAt(0,Sent,EAllowShrinking::No);
            LastWrite=Now;
        }
        else if (!WouldBlock(Network))
        {
            Error=TEXT("Потеряно соединение с гарнизоном.");
            return;
        }
    }
}
