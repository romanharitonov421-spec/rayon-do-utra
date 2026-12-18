#include "PhoenixHUD.h"

#include "Camera/CameraComponent.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "Engine/Font.h"
#include "FlightDeck.h"
#include "GameFramework/PlayerController.h"
#include "PhoenixRunner.h"

using namespace Deck;

namespace Cockpit
{
const FLinearColor Background(.003f,.009f,.018f,.96f);
const FLinearColor Card(.006f,.02f,.034f,.88f);
const FLinearColor Rail(.024f,.063f,.097f,.94f);
const FLinearColor Cyan(.065f,.91f,.79f);
const FLinearColor White(.87f,.95f,1);
const FLinearColor Grey(.44f,.61f,.72f);
const FLinearColor Amber(1,.51f,.135f);
const FLinearColor Alert(1,.15f,.12f);
const FLinearColor Blue(.18f,.54f,.91f);
}
using namespace Cockpit;

void APhoenixHUD::Block(float X,float Y,float Width,float Height,FLinearColor Ink)
{
    if (Width>0 && Height>0) DrawRect(Ink,X*UnitScale,Y*UnitScale,Width*UnitScale,Height*UnitScale);
}

void APhoenixHUD::LineAt(float X,float Y,float X2,float Y2,FLinearColor Ink,float Weight)
{
    DrawLine(X*UnitScale,Y*UnitScale,X2*UnitScale,Y2*UnitScale,Ink,Weight*UnitScale);
}

void APhoenixHUD::Caption(const FString& String,float X,float Y,float Size,FLinearColor Ink,
                           float Limit,bool bCenter)
{
    if (String.IsEmpty()) return;
    UFont* Font=GEngine->GetLargeFont();
    if (!Font) return;
    float Width=0,Height=0;
    GetTextSize(String,Width,Height,Font,1);
    float Factor=Size/FMath::Max(Height,1.f);
    if (Limit>0 && Width*Factor>Limit) Factor=Limit/FMath::Max(1.f,Width);
    const float Left=X-(bCenter?Width*Factor*.5f:0.f);
    DrawText(String,Ink,Left*UnitScale,(Y+(Size-Height*Factor)*.5f)*UnitScale,Font,Factor*UnitScale,false);
}

void APhoenixHUD::Meter(float X,float Y,float Width,double Progress,FLinearColor Ink)
{
    Block(X,Y,Width,5,Rail);
    Block(X,Y,Width*static_cast<float>(FMath::Clamp(Progress,0.,1.)),5,Ink);
}

void APhoenixHUD::Labels(const Row& Frame)
{
    const FVector Origin=Pilot->Eyes->GetComponentLocation();
    const auto& Cells=List(Pilot->Ship->Plan,TEXT("cells"));
    const Row Current=At(Cells,Int(Frame,TEXT("cell"),-1));
    if (!Current || !PlayerOwner) return;
    auto Nameplate=[&](const FString& S,FVector Point,float Height,FLinearColor Ink)
    {
        if (S.IsEmpty()) return;
        const FVector Local=Point-Place(Current);
        if (FMath::Abs(Local.X)>Number(Current,TEXT("width"))*Unit*.5 ||
            FMath::Abs(Local.Y)>Number(Current,TEXT("depth"))*Unit*.5) return;
        const double Distance=(Point-Origin).Size()/Unit;
        if (Distance>580 || Distance<21) return;
        FVector2D V;
        if (!PlayerOwner->ProjectWorldLocationToScreen(Point+FVector(0,0,Height*Unit),V,true)) return;
        const float X=static_cast<float>(V.X)/UnitScale,Y=static_cast<float>(V.Y)/UnitScale;
        if (Y<118 || Y>H-110 || X<90 || X>W-90) return;
        const float Width=FMath::Clamp(S.Len()*8.9f+28,85.f,264.f);
        Block(X-Width*.5f,Y-4,Width,27,Card);
        Caption(S,X,Y,17,Ink,Width-13,true);
    };
    for (const auto& Value:List(Frame,TEXT("people")))
    {
        const auto P=Value->AsObject();
        if (Int(P,TEXT("id"))==Int(Frame,TEXT("id"))) continue;
        Nameplate(Text(P,TEXT("name")),Place(Object(P,TEXT("at"))),81,Flag(P,TEXT("down"))?Alert:Cyan);
    }
    for (const auto& Value:List(Frame,TEXT("things")))
    {
        const auto T=Value->AsObject();
        const bool bDrone=Text(T,TEXT("model")).StartsWith(TEXT("bot"));
        const bool bSignal=Text(T,TEXT("model"))==TEXT("lamp");
        Nameplate(Text(T,TEXT("caption")),Place(Object(T,TEXT("at"))),bDrone?43:bSignal?12:53,bDrone?Alert:White);
    }
}

void APhoenixHUD::Duty(const Row& Frame)
{
    const Row Status=Object(Frame,TEXT("status"));
    const Row Route=Object(Frame,TEXT("course"));
    Block(23,22,386,87,Card);
    Block(23,22,4,87,Cyan);
    Caption(FString::Printf(TEXT("88  /  ВЕНАТОР       •       ПАЛУБА  %02d"),Int(Frame,TEXT("level"))+1),42,32,14,Cyan,350);
    Caption(Text(Status,TEXT("place")),42,51,26,White,348);
    Caption(Text(Status,TEXT("status")),42,83,15,Grey,350);
    const float Right=W-418;
    Block(Right,22,395,100,Card);
    Caption(TEXT("МАРШРУТ    /    M"),Right+18,33,14,Amber);
    Caption(Text(Route,TEXT("title")),Right+18,55,22,White,355);
    Caption(Text(Route,TEXT("hint")),Right+18,86,17,Flag(Route,TEXT("blocked"))?Alert:Cyan,355);
    const Row Next=At(List(Route,TEXT("path")),0);
    if (Next && Int(Next,TEXT("level"))==Int(Frame,TEXT("level")))
    {
        const FVector Vector=Place(Object(Next,TEXT("at")))-Place(Object(Frame,TEXT("feet")));
        const double Diff=FMath::DegreesToRadians(Vector.Rotation().Yaw+Pilot->Heading);
        const float X=W*.5f,Y=54;
        const float DX=static_cast<float>(FMath::Sin(Diff)),DY=static_cast<float>(-FMath::Cos(Diff));
        Block(X-54,Y-30,108,81,Card);
        LineAt(X+DX*14,Y+DY*14,X-DX*10-DY*10,Y-DY*10+DX*10,Cyan,3);
        LineAt(X+DX*14,Y+DY*14,X-DX*10+DY*10,Y-DY*10-DX*10,Cyan,3);
        Caption(FString::Printf(TEXT("%.1f м"),Vector.Size2D()/100.),X,Y+21,16,White,90,true);
    }
    Block(23,H-123,428,98,Card);
    Caption(FString::Printf(TEXT("%s    /    %s"),*Text(Frame,TEXT("rank")),*Text(Status,TEXT("job"))),
        42,H-111,18,White,388);
    Caption(FString::Printf(TEXT("%s      %d XP      %d кр."),*Text(Frame,TEXT("serviceNumber")),Int(Frame,TEXT("xp")),Int(Frame,TEXT("credits"))),
        42,H-85,16,Amber,390);
    Caption(Text(Status,TEXT("alert")),42,H-58,16,Grey,388);
    Block(W-410,H-95,387,70,Card);
    Caption(TEXT("F2  Дело     F3  Задания     F4  Снабжение"),W-393,H-82,16,White,355);
    Caption(TEXT("U  Камера       M  Карта       H  Помощь"),W-393,H-56,16,Grey,355);
    const int32 Signal=Int(Frame,TEXT("signal"),-1);
    if (Signal>=0)
    {
        Block(23,119,255,41,Card);
        Caption(FString::Printf(TEXT("Сигнал    %d%%"),Signal),39,125,17,Cyan);
        Meter(39,148,220,Signal*.01,Cyan);
    }
}

void APhoenixHUD::Combat(const Row& Battle)
{
    const int32 Hp=Int(Battle,TEXT("health"));
    const int32 Wave=Int(Battle,TEXT("wave"));
    const int32 Core=Int(Battle,TEXT("core"));
    const int32 Capacity=FMath::Max(1,Int(Battle,TEXT("maxCore")));
    Block(23,22,368,92,Card);
    Caption(FString::Printf(TEXT("ШЛЮЗ  06   /   ВОЛНА %d     %d с"),Wave,Int(Battle,TEXT("seconds"))),41,34,17,Cyan);
    Caption(Text(Battle,TEXT("stage")),41,57,20,White,331);
    Meter(41,90,330,static_cast<double>(Core)/Capacity,Core*3>Capacity?Cyan:Alert);
    Block(23,H-136,368,111,Card);
    Caption(FString::Printf(TEXT("HP  %d     ЩИТ  %d     БРОНЯ  %d"),Hp,Int(Battle,TEXT("shield")),Int(Battle,TEXT("armor"))),
        41,H-123,21,White,327);
    Meter(41,H-93,330,Hp*.01,Hp>32?Cyan:Alert);
    Caption(Text(Battle,TEXT("injury")),41,H-81,16,Hp<70?Alert:Grey,328);
    Caption(FString::Printf(TEXT("Z  Аптечки   %d       Q  ЭМИ   %.0f с"),Int(Battle,TEXT("kits")),Number(Battle,TEXT("pulse"))),
        41,H-56,15,Amber,328);
    const float Left=W-390;
    Block(Left,H-136,367,111,Card);
    Caption(Text(Battle,TEXT("gun")),Left+17,H-124,21,Cyan,327);
    const bool bDriving=Flag(Battle,TEXT("driving"));
    const double Reload=Number(Battle,TEXT("reload")),Lock=Number(Battle,TEXT("lock"));
    const int32 Heat=Int(Battle,TEXT("heat"));
    const FString Readout=bDriving ? FString::Printf(TEXT("Корпус   %d"),Int(Battle,TEXT("hull"))) :
        Reload>0?FString::Printf(TEXT("Батарея   %.1f"),Reload) :
        Lock>0?FString::Printf(TEXT("Перегрев   %.1f"),Lock) :
        FString::Printf(TEXT("%d    /    %d"),Int(Battle,TEXT("ammo")),Int(Battle,TEXT("reserve")));
    Caption(Readout,Left+17,H-95,30,Heat>84?Alert:White,323);
    Meter(Left+17,H-61,330,Heat*.01,Heat>84?Alert:Amber);
    Caption(FString::Printf(TEXT("Цели   %d      Урон   %d"),Int(Battle,TEXT("kills")),Int(Battle,TEXT("hits"))),
        Left+17,H-51,15,Grey,330);
    const FString Fx=Text(Battle,TEXT("feedback"));
    if (Fx==TEXT("Hit") || Fx==TEXT("Critical") || Fx==TEXT("Kill"))
    {
        for (int32 I : {-1,1})
            for (int32 J : {-1,1})
                LineAt(W*.5f+I*8,H*.5f+J*8,W*.5f+I*15,H*.5f+J*15,Fx==TEXT("Hit")?White:Alert,2);
    }
    if (Fx==TEXT("Hurt"))
    {
        Block(0,0,6,H,Alert); Block(W-6,0,6,H,Alert);
    }
    if (Hp<=0)
    {
        Block(W*.5f-238,H*.5f-49,476,97,Card);
        Caption(TEXT("БОЕЦ РАНЕН"),W*.5f,H*.5f-31,23,Alert,430,true);
        Caption(FString::Printf(TEXT("Эвакуация или помощь союзника    %.0f с"),Number(Battle,TEXT("recover"))),
            W*.5f,H*.5f+7,17,White,430,true);
    }
    Meter(W*.5f-115,H*.5f+32,230,Number(Battle,TEXT("progress")),Cyan);
}

void APhoenixHUD::Chart(const Row& Frame)
{
    const Row Plan=Pilot->Ship->Plan;
    const auto& Cells=List(Plan,TEXT("cells"));
    const auto& Levels=List(Plan,TEXT("levels"));
    const auto& Goals=List(Frame,TEXT("goals"));
    const Row Course=Object(Frame,TEXT("course"));
    const int32 Current=Int(Frame,TEXT("level"));
    const int32 Mask=Int(Frame,TEXT("access"));
    const float Sidebar=W-385;
    const float X0=38,Y0=145,X1=Sidebar-22,Y1=H-113;
    const float MouseX=Pilot->ClickX/UnitScale,MouseY=Pilot->ClickY/UnitScale;
    auto Hit=[&](float X,float Y,float Width,float Height)
    {
        if (!Pilot->bClicked || MouseX<X || MouseX>X+Width || MouseY<Y || MouseY>Y+Height) return false;
        Pilot->bClicked=false;
        return true;
    };
    Block(0,0,W,H,Background);
    Caption(TEXT("ВЕНАТОР     /     НАВИГАЦИЯ"),38,28,25,White);
    Caption(TEXT("M   закрыть     PgUp / PgDn   палубы     + / –   масштаб     Home   ко мне"),W-726,31,16,Grey,680);
    const float Tab=(W-76)/FMath::Max(Levels.Num(),1);
    for (int32 I=0;I<Levels.Num();++I)
    {
        const float X=38+I*Tab;
        if (Hit(X,76,Tab-4,46)) {Pilot->ChartLevel=I; Pilot->ChartZoom=1;}
        Block(X,76,Tab-4,46,I==Pilot->ChartLevel?Rail:Card);
        if (I==Current) Block(X,76,Tab-4,3,Cyan);
        Caption(Levels[I]->AsString(),X+11,88,18,I==Pilot->ChartLevel?White:Grey,Tab-24);
    }
    const int32 Level=Pilot->ChartLevel;
    double East=-1.e6,West=1.e6,South=1.e6,North=-1.e6;
    for (const auto& Item:Cells)
    {
        const auto Def=Item->AsObject();
        if (Int(Def,TEXT("level"))!=Level) continue;
        const double X=Number(Def,TEXT("x")),Y=Number(Def,TEXT("y"));
        const double A=Number(Def,TEXT("width"))*.5,D=Number(Def,TEXT("depth"))*.5;
        West=FMath::Min(West,X-A);East=FMath::Max(East,X+A);
        South=FMath::Min(South,Y-D);North=FMath::Max(North,Y+D);
    }
    const double Zoom=FMath::Min((X1-X0-35)/(East-West),(Y1-Y0-25)/(North-South))*Pilot->ChartZoom;
    FVector2D Focus((East+West)*.5,(South+North)*.5);
    const Row Foot=Object(Frame,TEXT("feet"));
    if (Pilot->ChartZoom>1.)
    {
        Row Target=Level==Current?Foot:Row{};
        if (!Target)
            for (const auto& Item:List(Course,TEXT("path")))
                if (Int(Item->AsObject(),TEXT("level"))==Level) Target=Object(Item->AsObject(),TEXT("at"));
        if (Target) Focus=FVector2D(Number(Target,TEXT("x")),Number(Target,TEXT("y")));
    }
    auto Plot=[&](const Row& P)
    {
        return FVector2f(static_cast<float>((X1+X0)*.5+(Number(P,TEXT("x"))-Focus.X)*Zoom),
                         static_cast<float>((Y1+Y0)*.5-(Number(P,TEXT("y"))-Focus.Y)*Zoom));
    };
    auto Inside=[&](FVector2f P){return P.X>X0+5 && P.Y>Y0+5 && P.X<X1-5 && P.Y<Y1-5;};
    Block(X0,Y0,X1-X0,Y1-Y0,Card);
    for (float X=X0;X<X1;X+=33) LineAt(X,Y0,X,Y1,FLinearColor(.07f,.17f,.24f,.2f));
    for (float Y=Y0;Y<Y1;Y+=33) LineAt(X0,Y,X1,Y,FLinearColor(.07f,.17f,.24f,.2f));
    for (const auto& Item:Cells)
    {
        const Row C=Item->AsObject();
        if (Int(C,TEXT("level"))!=Level) continue;
        const auto Center=Plot(C);
        const float Dx=static_cast<float>(Number(C,TEXT("width"))*Zoom*.5);
        const float Dy=static_cast<float>(Number(C,TEXT("depth"))*Zoom*.5);
        const float Left=FMath::Max(X0,Center.X-Dx)+2,Top=FMath::Max(Y0,Center.Y-Dy)+2;
        const float Width=FMath::Min(X1,Center.X+Dx)-Left-2,Height=FMath::Min(Y1,Center.Y+Dy)-Top-2;
        if (Width<=2 || Height<=2) continue;
        const int32 Room=Int(C,TEXT("room"));
        const int32 CellId=Int(C,TEXT("id"));
        const bool bLift=Int(C,TEXT("lift"),-1)>=0 || Int(C,TEXT("shuttle"),-1)>=0;
        const bool bClosed=(Room>0 && !(Mask&(1<<Room))) || (Level>=4 && !(Mask&(1<<6)));
        const FLinearColor Fill=bClosed?FLinearColor(.17f,.037f,.047f):
            bLift?FLinearColor(.19f,.113f,.045f):Room>0?FLinearColor(.01f,.14f,.155f):Rail;
        Block(Left,Top,Width,Height,Fill);
        const float X=Left+Width*.5f,Y=Top+Height*.5f;
        if (Width>26 && Height>15)
            Caption(Text(C,TEXT("title")),X,Y-10,16,bClosed?Alert:bLift?Amber:White,Width-6,true);
        if (Hit(Left,Top,Width,Height))
        {
            for (const auto& G:Goals)
            {
                if (Int(G->AsObject(),TEXT("cell"))!=CellId)continue;
                Pilot->Choose(Text(G->AsObject(),TEXT("key")));
                break;
            }
        }
    }
    for (const auto& Item:List(Plan,TEXT("gates")))
    {
        const auto Gate=Item->AsObject();
        if (Int(At(Cells,Int(Gate,TEXT("a"))),TEXT("level"))!=Level) continue;
        const auto V=Plot(Gate);
        if (!Inside(V)) continue;
        const bool bOpen=Value(List(Frame,TEXT("openings")),Int(Gate,TEXT("id")))>=97;
        Block(V.X-3,V.Y-3,6,6,bOpen?Cyan:Grey);
    }
    FVector2f Last(0,0);
    if (Current==Level) Last=Plot(Foot);
    for (const auto& Item:List(Course,TEXT("path")))
    {
        const Row Step=Item->AsObject();
        if (Int(Step,TEXT("level"))!=Level) {Last=FVector2f(0,0);continue;}
        const auto P=Plot(Object(Step,TEXT("at")));
        if (Inside(P))
        {
            if (Inside(Last)) LineAt(Last.X,Last.Y,P.X,P.Y,Cyan,2.4f);
            Block(P.X-4,P.Y-4,8,8,Amber);
        }
        Last=P;
    }
    if (Current==Level)
    {
        const auto P=Plot(Foot);
        const float A=FMath::DegreesToRadians(-Pilot->Heading);
        const float DX=FMath::Cos(A),DY=FMath::Sin(A);
        if (Inside(P))
        {
            Block(P.X-6,P.Y-6,12,12,White);
            LineAt(P.X,P.Y,P.X+17*DX,P.Y+17*DY,Amber,4);
        }
    }
    Block(Sidebar,Y0,W-Sidebar-38,Y1-Y0,Card);
    Caption(TEXT("ЦЕЛЬ     /     КОЛЕСО ИЛИ ↑ ↓"),Sidebar+17,Y0+11,16,Cyan,314);
    const int32 Limit=12;
    const float StepHeight=(Y1-Y0-56)/Limit;
    Pilot->ChartOffset=FMath::Clamp(Pilot->ChartOffset,0,FMath::Max(Goals.Num()-Limit,0));
    for (int32 N=0;N<Limit;++N)
    {
        const Row Point=At(Goals,Pilot->ChartOffset+N);
        if (!Point) break;
        const FString Key=Text(Point,TEXT("key"));
        const float Y=Y0+43+StepHeight*N;
        const auto Cell=At(Cells,Int(Point,TEXT("cell")));
        const int32 Destination=Int(Cell,TEXT("level"));
        if (Key==Text(Course,TEXT("key"))) Block(Sidebar+9,Y,326,StepHeight-3,Rail);
        Caption(FString::Printf(TEXT("%02d"),Destination+1),Sidebar+18,Y+7,16,Grey);
        const auto Ink=!Flag(Point,TEXT("access"))?Alert:Flag(Point,TEXT("job"))?Amber:White;
        Caption(Text(Point,TEXT("name")),Sidebar+56,Y+6,17,Ink,270);
        if (Hit(Sidebar+9,Y,326,StepHeight-3))
        {
            Pilot->Choose(Key);
            Pilot->ChartLevel=Destination;
            Pilot->ChartZoom=1;
        }
    }
    Caption(Text(Course,TEXT("title"))+TEXT("    /    ")+Text(Course,TEXT("hint")),
        38,H-91,22,Flag(Course,TEXT("blocked"))?Alert:Cyan,W-90);
    Caption(TEXT("Белый маркер — вы       Бирюза — путь       Оранжевый — лифт или цель       Красный — нет допуска"),
        38,H-52,16,Grey,W-90);
}

void APhoenixHUD::Help()
{
    const float X=W*.5f-338,Y=H*.5f-243;
    Block(X,Y,676,486,Background);
    Caption(TEXT("ПАМЯТКА СМЕНЫ    /    H"),X+30,Y+23,23,Cyan);
    const TCHAR* Lines[]={
        TEXT("WASD    Ходьба        Мышь    Обзор        Shift    Бег"),
        TEXT("E    Дверь, терминал, лифт вверх        Shift + E    Вниз"),
        TEXT("M    Карта        G / Shift + G    Цели        F6    Проводник"),
        TEXT("U    Камера        I    Инверсия        F8    Интерфейс"),
        TEXT("F1    Взвод        F2    Дело        F3    Задания        F4    Склад"),
        TEXT("Y    Рация        R    Освободить руки        Tab    Закрыть"),
        TEXT("B    Арсенал и тир        N    Спарринг        F    Техника"),
        TEXT("ЛКМ    Атака        ПКМ    Прицел / блок        1–3    Оружие"),
        TEXT("R    Батарея        Ctrl    Присесть        E    Удерживать у цели"),
        TEXT("Q    ЭМИ        Z    Аптечка        Пробел    Рывок JET"),
        TEXT("V    Звук      F9    Снимок экрана      Alt + F4    Выход")
    };
    int32 I=0;
    for (const auto* S:Lines) Caption(S,X+30,Y+73+I++*35,19,White,617);
}

void APhoenixHUD::DrawHUD()
{
    Super::DrawHUD();
    if (!Canvas || !PlayerOwner || Canvas->SizeX<=0 || Canvas->SizeY<=0)return;
    Pilot=Cast<APhoenixRunner>(PlayerOwner->GetPawn());
    if (!Pilot) return;
    UnitScale=FMath::Min(Canvas->SizeX/1440.f,Canvas->SizeY/810.f);
    W=Canvas->SizeX/UnitScale;
    H=Canvas->SizeY/UnitScale;
    const auto& Link=Pilot->Link;
    if (!Link.Ready())
    {
        Block(0,0,W,H,Background);
        Caption(TEXT("ФЕНИКС     /     88-Й КОРПУС"),W*.5f,H*.5f-62,32,Cyan,W-100,true);
        Caption(Link.Error.IsEmpty()?Link.Progress:Link.Error,W*.5f,H*.5f,22,
            Link.Error.IsEmpty()?White:Alert,W-120,true);
        if (!Link.Error.IsEmpty())
            Caption(TEXT("Esc   /   выход"),W*.5f,H*.5f+64,16,Grey,230,true);
        return;
    }
    const Row& Frame=Link.State;
    if (Pilot->bChart) {Chart(Frame);return;}
    const bool bPage=Object(Frame,TEXT("menu")).IsValid();
    const FString Notice=Text(Frame,TEXT("notice"));
    if (!bPage && !Pilot->bMinimal)
    {
        const Row Battle=Object(Frame,TEXT("battle"));
        Labels(Frame);
        if (Battle) Combat(Battle);
        else Duty(Frame);
        const float X=W*.5f,Y=H*.5f;
        Block(X-2,Y-2,4,4,White);
        const Row Status=Object(Frame,TEXT("status"));
        const float Hint=(W-935)*.5f;
        Block(X-Hint,H-92,Hint*2,62,Card);
        Caption(Text(Status,TEXT("text")),X,H-81,19,Cyan,Hint*2-18,true);
        Caption(Text(Status,TEXT("task")),X,H-55,15,White,Hint*2-18,true);
    }
    if (!Notice.IsEmpty() && (!Pilot->bMinimal || bPage))
    {
        const float Center=bPage?W*.263f:W*.5f;
        const float Y=bPage?H-88:137;
        Block(Center-303,Y,606,45,Card);
        Caption(Notice,Center,Y+11,19,Amber,570,true);
    }
    if (Pilot->bHelp && !bPage) Help();
}
