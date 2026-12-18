#include "PhoenixRunner.h"

#include "Camera/CameraComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/GameViewportClient.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "FlightDeck.h"
#include "GameFramework/PlayerController.h"
#include "GameFramework/PlayerStart.h"
#include "HAL/PlatformMisc.h"
#include "InputCoreTypes.h"
#include "Misc/CommandLine.h"
#include "PhoenixHUD.h"
#include "UnrealClient.h"
#include "Widgets/SWidget.h"

using namespace Deck;

APhoenixMode::APhoenixMode()
{
    DefaultPawnClass=APhoenixRunner::StaticClass();
    HUDClass=APhoenixHUD::StaticClass();
}

void APhoenixMode::InitGame(const FString& MapName,const FString& Options,FString& ErrorMessage)
{
    Super::InitGame(MapName,Options,ErrorMessage);
    UWorld* World=GetWorld();
    if (World && !TActorIterator<APlayerStart>(World)) World->SpawnActor<APlayerStart>();
}

APhoenixRunner::APhoenixRunner()
{
    PrimaryActorTick.bCanEverTick=true;
    SetRootComponent(CreateDefaultSubobject<USceneComponent>(TEXT("Foot")));
    Eyes=CreateDefaultSubobject<UCameraComponent>(TEXT("View"));
    Eyes->SetupAttachment(GetRootComponent());
    Eyes->bUsePawnControlRotation=false;
    Eyes->FieldOfView=86;
    Eyes->bConstrainAspectRatio=false;
}

void APhoenixRunner::BeginPlay()
{
    Super::BeginPlay();
    bSmoke=FParse::Param(FCommandLine::Get(),TEXT("PhoenixSmoke"));
    bQuiet=bSmoke || FParse::Param(FCommandLine::Get(),TEXT("nosound"));
    Ship=GetWorld()->SpawnActor<AFlightDeck>();
    if (!Ship)
        Link.Error=TEXT("Не удалось создать корабль.");
    else if (Ship->Prepare(Link.Error))
        Link.Start();
    Boot=FPlatformTime::Seconds();
}

void APhoenixRunner::EndPlay(const EEndPlayReason::Type Reason)
{
    RemoveMenu();
    Link.Stop();
    if (IsValid(Ship) && Reason==EEndPlayReason::Destroyed) Ship->Destroy();
    Super::EndPlay(Reason);
}

void APhoenixRunner::Cursor(APlayerController* PC,bool bOn)
{
    if (bCursor==bOn) return;
    bCursor=bOn;
    PC->bShowMouseCursor=bOn;
    if (bOn)
    {
        FInputModeGameAndUI Mode;
        Mode.SetLockMouseToViewportBehavior(EMouseLockMode::DoNotLock);
        Mode.SetHideCursorDuringCapture(false);
        PC->SetInputMode(Mode);
    }
    else PC->SetInputMode(FInputModeGameOnly().SetConsumeCaptureMouseDown(false));
}

void APhoenixRunner::Choose(const FString& Goal)
{
    if (bChart && !Goal.IsEmpty()) Link.Order(TEXT("goal"),0,Goal);
}

void APhoenixRunner::Observe(APlayerController* PC)
{
    const Row& Frame=Link.State;
    const int32 Rev=Int(Frame,TEXT("rev"));
    if (Revision!=Rev)
    {
        Heading=static_cast<float>(Number(Frame,TEXT("yaw")));
        Pitch=static_cast<float>(Number(Frame,TEXT("pitch")));
        Feet=Place(Object(Frame,TEXT("feet")));
        Arm=0;
        if (Revision<0) UE_LOG(LogTemp,Display,TEXT("PHX link.ready | protocol 1"));
        else UE_LOG(LogTemp,Display,TEXT("PHX avatar.changed | registered %d | combat %d"),
            Int(Frame,TEXT("id"))>0?1:0,Object(Frame,TEXT("battle")).IsValid()?1:0);
        Revision=Rev;
    }
    const Row Page=Object(Frame,TEXT("menu"));
    if (Int(Page,TEXT("token"))!=PageToken)
    {
        RemoveMenu();
        if (Page && !bSmoke) Menu(Page);
    }
    if (Flag(Frame,TEXT("map")) && !bChart)
    {
        ChartLevel=Int(Frame,TEXT("level"));
        ChartOffset=0;
        ChartZoom=1;
    }
    bChart=Flag(Frame,TEXT("map"));
    Cursor(PC,!bSmoke && (Page.IsValid() || bChart));
    const Row Battle=Object(Frame,TEXT("battle"));
    const int32 Fx=Int(Battle,TEXT("fx"));
    if (Fx!=0 && Fx!=LastFx)
    {
        const FString Kind=Text(Battle,TEXT("feedback"));
        if (Kind==TEXT("Fire") || Kind==TEXT("Melee")) Kick=1;
        LastFx=Fx;
    }
}

void APhoenixRunner::Controls(APlayerController* PC,float Delta)
{
    bClicked=false;
    auto Tap=[PC](FKey Key){ return PC->WasInputKeyJustPressed(Key); };
    auto Held=[PC](FKey Key){ return PC->IsInputKeyDown(Key); };
    if (Tap(EKeys::F9))
    {
        FScreenshotRequest::RequestScreenshot(true);
        return;
    }
    if (Tap(EKeys::Tab) || Tap(EKeys::Escape))
    {
        if (bChart || PageToken) Link.Order(TEXT("close"));
        bHelp=false;
        return;
    }
    if (PageToken) return;
    if (Tap(EKeys::M)) {Link.Order(TEXT("map"));return;}
    const bool bShift=Held(EKeys::LeftShift)||Held(EKeys::RightShift);
    if (Tap(EKeys::G)) Link.Order(TEXT("cycle"),bShift?-1:1);
    if (bChart)
    {
        const int32 Steps=List(Ship->Plan,TEXT("levels")).Num();
        const int32 Goals=List(Link.State,TEXT("goals")).Num();
        if (Tap(EKeys::PageUp)||Tap(EKeys::Right)) ChartLevel=FMath::Min(ChartLevel+1,Steps-1);
        if (Tap(EKeys::PageDown)||Tap(EKeys::Left)) ChartLevel=FMath::Max(ChartLevel-1,0);
        if (Tap(EKeys::Home)) {ChartLevel=Int(Link.State,TEXT("level"));ChartZoom=1;}
        if (Tap(EKeys::MouseScrollDown)||Tap(EKeys::Down)) ChartOffset=FMath::Min(ChartOffset+1,FMath::Max(Goals-12,0));
        if (Tap(EKeys::MouseScrollUp)||Tap(EKeys::Up)) ChartOffset=FMath::Max(ChartOffset-1,0);
        if (Tap(EKeys::Equals)||Tap(EKeys::Add)) ChartZoom=FMath::Min(ChartZoom*1.35f,3.3f);
        if (Tap(EKeys::Hyphen)||Tap(EKeys::Subtract)) ChartZoom=FMath::Max(ChartZoom/1.35f,1.f);
        if (Tap(EKeys::LeftMouseButton))
        {
            float X=0,Y=0;
            bClicked=PC->GetMousePosition(X,Y);
            ClickX=FMath::RoundToInt(X);
            ClickY=FMath::RoundToInt(Y);
        }
        return;
    }

    if (Tap(EKeys::F1)) Link.Order(TEXT("unit"));
    if (Tap(EKeys::F2)) Link.Order(TEXT("profile"));
    if (Tap(EKeys::F3)) Link.Order(TEXT("tasks"));
    if (Tap(EKeys::F4)) Link.Order(TEXT("supply"));
    if (Tap(EKeys::F6)) Link.Order(TEXT("guide"));
    if (Tap(EKeys::Y)) Link.Order(TEXT("radio"));
    if (Tap(EKeys::B)) Link.Order(TEXT("armory"));
    if (Tap(EKeys::U)) bThird=!bThird;
    if (Tap(EKeys::I)) bInvert=!bInvert;
    if (Tap(EKeys::V)) bQuiet=!bQuiet;
    if (Tap(EKeys::H)) bHelp=!bHelp;
    if (Tap(EKeys::F8)) bMinimal=!bMinimal;

    float X=0,Y=0;
    PC->GetInputMouseDelta(X,Y);
    const bool bFight=Object(Link.State,TEXT("battle")).IsValid();
    bAim=bFight && Held(EKeys::RightMouseButton);
    const float Speed=bAim?.072f:.145f;
    Heading=FMath::UnwindDegrees(Heading-X*Speed);
    Pitch=FMath::Clamp(Pitch+(bInvert?Y:-Y)*Speed,-78.f,78.f);
    const int32 Buttons=(Held(EKeys::LeftMouseButton)?1:0)|(bAim?2:0)|(Held(EKeys::LeftControl)?4:0)|
        (bShift?8:0)|(Held(EKeys::E)?16:0);
    const int32 Feed=(Held(EKeys::W)?1:0)-(Held(EKeys::S)?1:0);
    const int32 Side=(Held(EKeys::D)?1:0)-(Held(EKeys::A)?1:0);
    ToNextMove-=Delta;
    if (ToNextMove<=0 || (ToNextMove<.013f && (Buttons!=PreviousButtons || SavedFeed!=Feed+3*Side)) || Tap(EKeys::E))
    {
        Link.Move(static_cast<float>(Feed),static_cast<float>(Side),Heading,Pitch,Buttons);
        PreviousButtons=Buttons;
        SavedFeed=Feed+3*Side;
        ToNextMove=.032f;
    }
    if (!bFight)
    {
        if (Tap(EKeys::E)) Link.Order(TEXT("use"),bShift?1:0);
        if (Tap(EKeys::R)) Link.Order(TEXT("drop"));
        return;
    }
    if (Tap(EKeys::One)) Link.Order(TEXT("slot"),1);
    if (Tap(EKeys::Two)) Link.Order(TEXT("slot"),2);
    if (Tap(EKeys::Three)) Link.Order(TEXT("slot"),3);
    if (Tap(EKeys::R)) Link.Order(TEXT("reload"));
    if (Tap(EKeys::Q)) Link.Order(TEXT("pulse"));
    if (Tap(EKeys::Z)) Link.Order(TEXT("treat"));
    if (Tap(EKeys::F)) Link.Order(TEXT("board"));
    if (Tap(EKeys::SpaceBar)) Link.Order(TEXT("jet"));
    if (Tap(EKeys::N)) Link.Order(TEXT("spar"));
}

void APhoenixRunner::Camera(float Delta)
{
    const Row& Frame=Link.State;
    const Row Battle=Object(Frame,TEXT("battle"));
    const FVector Target=Place(Object(Frame,TEXT("feet")));
    const bool bLift=Flag(Frame,TEXT("pod")) || Int(Frame,TEXT("car"),-1)>=0;
    Feet=(Target-Feet).SizeSquared()>FMath::Square(355.) || bLift ? Target :
        FMath::VInterpTo(Feet,Target,Delta,24.f);
    SetActorLocation(Feet);
    const bool bStudio=Int(Frame,TEXT("id"))==0 || Object(Frame,TEXT("fitting")).IsValid();
    const float Clock=static_cast<float>(Number(Frame,TEXT("clock")));
    const double Bob=Flag(Frame,TEXT("moving"))&&!bLift?FMath::Sin(Clock*12.f)*.64:0.;
    const FVector Eye=Feet+FVector(0,0,(Number(Frame,TEXT("eye"))+Bob)*Unit);
    Kick=FMath::Max(0.f,Kick-Delta*7.9f);
    FRotator Aim(-Pitch+Kick*.8,-Heading,0);
    const float Goal=bThird && !bAim?static_cast<float>(Number(Frame,TEXT("boom"))):0.f;
    Arm=Goal<Arm?Goal:FMath::FInterpTo(Arm,Goal,Delta,14.f);
    const bool bFollow=Arm>.26f;
    FVector Pos=Eye;
    if (bFollow) Pos+=(-Aim.Vector()*132.+FVector(0,0,27))*Unit*Arm;
    if (bStudio)
    {
        // Leave the right-hand side of the viewport free for the Slate panel.
        Pos=Feet+FVector(130,0,49)*Unit;
        Aim=(Feet+FVector(0,-29,38)*Unit-Pos).Rotation();
    }
    const float Fov=bStudio?68.f:static_cast<float>(Number(Battle,TEXT("fov"),86));
    Eyes->SetWorldLocationAndRotation(Pos,Aim);
    Eyes->SetFieldOfView(FMath::FInterpTo(Eyes->FieldOfView,Fov,Delta,17.f));
    Ship->DrawScene(Frame,{Feet,Eye,Aim,bFollow,bStudio,bAim,Kick},Delta);
    if (!Ship->Problem.IsEmpty()) Link.Error=Ship->Problem;
}

void APhoenixRunner::Smoke()
{
    const double Now=FPlatformTime::Seconds();
    if (Now-Boot>65. || !Link.Error.IsEmpty())
    {
        UE_LOG(LogTemp,Error,TEXT("PHX smoke.failed | step %d | %s"),SmokeStep,*Link.Error);
        FPlatformMisc::RequestExit(false);
        bSmoke=false;
        return;
    }
    if (!Link.Ready() || Now<NextStep) return;
    NextStep=Now+.07;
    const Row& Frame=Link.State;
    const Row Page=Object(Frame,TEXT("menu"));
    switch (SmokeStep)
    {
        case 0:
            if (!Page || Int(Frame,TEXT("id"))!=0) return;
            FScreenshotRequest::RequestScreenshot(true);
            Link.Order(TEXT("click"),0,TEXT("Проверка"),Int(Page,TEXT("token")));
            break;
        case 1:
            if (Int(Frame,TEXT("id"))<=0) return;
            Link.Order(TEXT("close"));
            break;
        case 2:
            if (Page) return;
            Link.Order(TEXT("map"));
            break;
        case 3:
            if (!bChart || List(Frame,TEXT("goals")).Num()<12) return;
            FScreenshotRequest::RequestScreenshot(true);
            Link.Order(TEXT("close"));
            break;
        case 4:
            if (bChart) return;
            Link.Move(0,0,90,0,0);
            Link.Order(TEXT("use"));
            NextStep=Now+.75;
            break;
        case 5:
            if (-Place(Object(Frame,TEXT("feet"))).Y<315*Unit)
            {
                Link.Move(1,0,90,0,8);
                if (Place(Object(Frame,TEXT("feet"))).Y>-110*Unit &&
                    Text(Object(Frame,TEXT("status")),TEXT("text")).StartsWith(TEXT("E · ")))
                    Link.Order(TEXT("use"));
                return;
            }
            Link.Move(0,0,90,0,0);
            Link.Order(TEXT("use"));
            break;
        case 6:
            if (!Text(Object(Frame,TEXT("status")),TEXT("task")).Contains(TEXT("2/3"))) return;
            bThird=true;
            NextStep=Now+.85;
            break;
        case 7:
            FScreenshotRequest::RequestScreenshot(true);
            NextStep=Now+1.;
            break;
        case 8:
            UE_LOG(LogTemp,Display,TEXT("PHX smoke.passed | register map hatch walk academy"));
            FPlatformMisc::RequestExit(false);
            bSmoke=false;
            return;
    }
    ++SmokeStep;
}

void APhoenixRunner::Tick(float DeltaSeconds)
{
    Super::Tick(DeltaSeconds);
    APlayerController* PC=Cast<APlayerController>(GetController());
    if (!PC) return;
    Link.Tick();
    if (!Link.Ready())
    {
        if (!Link.Error.IsEmpty())
        {
            RemoveMenu();
            Cursor(PC,true);
            if (PC->WasInputKeyJustPressed(EKeys::Escape)) FPlatformMisc::RequestExit(false);
        }
        if (bSmoke) Smoke();
        return;
    }
    Observe(PC);
    if (bSmoke) Smoke();
    else Controls(PC,DeltaSeconds);
    Camera(DeltaSeconds);
    Listen();
}
