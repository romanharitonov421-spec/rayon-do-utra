#include "FlightDeck.h"

#include "Animation/AnimSequence.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/PointLightComponent.h"
#include "Components/SkeletalMeshComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/SkeletalMesh.h"
#include "Engine/StaticMesh.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/CommandLine.h"
#include "glTFRuntimeAsset.h"
#include "glTFRuntimeFunctionLibrary.h"

using namespace Deck;

AFlightDeck::AFlightDeck()
{
    PrimaryActorTick.bCanEverTick=false;
    SetRootComponent(CreateDefaultSubobject<USceneComponent>(TEXT("Hull")));
    LevelRoot=CreateDefaultSubobject<USceneComponent>(TEXT("Deck"));
    LevelRoot->SetupAttachment(GetRootComponent());
}

template<typename Component>
Component* AFlightDeck::Attach(USceneComponent* Parent)
{
    Component* Part=NewObject<Component>(this);
    Part->SetMobility(EComponentMobility::Movable);
    Part->SetupAttachment(Parent);
    if constexpr (TIsDerivedFrom<Component,UPrimitiveComponent>::Value)
    {
        Part->SetCollisionEnabled(ECollisionEnabled::NoCollision);
        Part->SetGenerateOverlapEvents(false);
        Part->SetCanEverAffectNavigation(false);
    }
    AddInstanceComponent(Part);
    Part->RegisterComponent();
    return Part;
}

bool AFlightDeck::Prepare(FString& Error)
{
    Plan=File(TEXT("ship.json"));
    Stage=File(TEXT("stage.json"));
    Catalogue=Object(Stage,TEXT("meshes"));
    if (!Catalogue || Int(Plan,TEXT("version"))!=PhoenixProtocol::Version || List(Plan,TEXT("gates")).Num()!=PhoenixProtocol::DoorCount ||
        List(Plan,TEXT("stops")).Num()!=6 || List(Stage,TEXT("objects")).IsEmpty())
    {
        Error=TEXT("Не прочитан план корабля. Проверьте Content/FlightDeck.");
        return false;
    }
    FglTFRuntimeConfig Config;
    Config.bAllowExternalFiles=false;
    Config.SceneScale=100.f;
    // GLB -Z forward, X right and Y up -> Unreal X forward, Y right and Z up.
    Config.TransformBaseType=EglTFRuntimeTransformBaseType::Matrix;
    Config.BasisMatrix=FMatrix(FPlane(0,1,0,0),FPlane(0,0,1,0),FPlane(-1,0,0,0),FPlane(0,0,0,1));
    Library=UglTFRuntimeFunctionLibrary::glTFLoadAssetFromFilename(Content(TEXT("Phoenix.glb")),false,Config);
    Guard=UglTFRuntimeFunctionLibrary::glTFLoadAssetFromFilename(Content(TEXT("Guard88.glb")),false,Config);
    if (!Library || !Guard || !Mesh(TEXT("hatch")))
    {
        Error=TEXT("Ошибка glTFRuntime при открытии моделей. Проверьте целостность архива.");
        return false;
    }
    FglTFRuntimeSkeletalMeshConfig Skin;
    Skin.MaterialsConfig.bGeneratesMipMaps=true;
    BodyMesh=Guard->LoadSkeletalMesh(0,0,Skin);
    if (!BodyMesh)
    {
        Error=TEXT("Не удалось собрать скелет Guard88.");
        return false;
    }
    for (const TCHAR* Clip : {TEXT("Stand"),TEXT("Walk"),TEXT("Scan"),
        TEXT("Rifle"),TEXT("RifleWalk"),TEXT("Pistol"),TEXT("PistolWalk"),TEXT("Blade"),TEXT("BladeWalk"),
        TEXT("KneelRifle"),TEXT("KneelRifleWalk"),TEXT("KneelPistol"),TEXT("KneelPistolWalk"),
        TEXT("KneelBlade"),TEXT("KneelBladeWalk")})
    {
        UAnimSequence* Sequence=Guard->LoadSkeletalAnimationByName(BodyMesh,Clip,FglTFRuntimeSkeletalAnimationConfig());
        if (!Sequence)
        {
            Error=FString::Printf(TEXT("Нет анимации Guard88 / %s"),Clip);
            return false;
        }
        Motions.Add(Sequence);
    }
    const int32 Count=FParse::Param(FCommandLine::Get(),TEXT("PhoenixLite")) ? 7 : 14;
    for (int32 I=0;I<=Count;++I)
    {
        auto* Lamp=Attach<UPointLightComponent>(GetRootComponent());
        Lamp->SetVisibility(false);
        Lamp->SetCastShadows(I>0 && I<=2 && Count>7);
        Lamp->SetUseInverseSquaredFalloff(false);
        Lamp->SetLightFalloffExponent(2.6f);
        if (I==0) Fill=Lamp;
        else Lamps.Add(Lamp);
    }
    Floor(-1,{});
    if (!Problem.IsEmpty())
    {
        Error=Problem;
        return false;
    }
    UE_LOG(LogTemp,Display,TEXT("PHX assets.ready | %d sectors | %d models | %d animations"),
        List(Plan,TEXT("cells")).Num(),Catalogue->Values.Num(),Motions.Num());
    return true;
}

UStaticMesh* AFlightDeck::Mesh(const FString& Model)
{
    if (const auto* Found=Cache.Find(Model)) return Found->Get();
    const int32 Id=Int(Catalogue,*Model,-1);
    FglTFRuntimeStaticMeshConfig Options;
    Options.MaterialsConfig.bGeneratesMipMaps=true;
    UStaticMesh* Result=Id>=0 ? Library->LoadStaticMesh(Id,Options) : nullptr;
    if (!Result)
    {
        if (Problem.IsEmpty())
        {
            Problem=TEXT("Нет модели оборудования / ")+Model;
            UE_LOG(LogTemp,Error,TEXT("PHX mesh.failed | %s"),*Model);
        }
        return nullptr;
    }
    Cache.Add(Model,Result);
    return Result;
}

void AFlightDeck::Floor(int32 Index,const Row& Frame)
{
    TArray<int32> Visible;
    if (Index<0) Visible.Add(-1);
    else for (const auto& Cell:List(Frame,TEXT("visible"))) Visible.Add(static_cast<int32>(Cell->AsNumber()));
    if (Layer==Index && Visible==VisibleCells) return;
    if (Layer!=Index) Positions.Reset();
    VisibleCells=MoveTemp(Visible);
    Layer=Index;
    for (auto& Pair: Sections) Pair.Value->ClearInstances();
    Lights.Reset();
    Hatches.Reset();
    LastLightAt=FVector(1.e8,0,0);
    TMap<FString,TArray<FTransform>> Batches;
    for (const auto& Item: List(Stage,TEXT("objects")))
    {
        const auto Def=Item->AsObject();
        if (Int(Def,TEXT("level"))!=Index || !VisibleCells.Contains(Int(Def,TEXT("section")))) continue;
        const FVector Scale(Number(Def,TEXT("sx")),Number(Def,TEXT("sy")),Number(Def,TEXT("sz")));
        Batches.FindOrAdd(Text(Def,TEXT("model"))).Emplace(
            FRotator(0,-Number(Def,TEXT("yaw")),0),Place(Def),Scale);
    }
    for (const auto& Pair: Batches)
    {
        auto& Group=Sections.FindOrAdd(Pair.Key);
        if (!Group)
        {
            UStaticMesh* Asset=Mesh(Pair.Key);
            if (!Asset) {Sections.Remove(Pair.Key);continue;}
            Group=Attach<UInstancedStaticMeshComponent>(LevelRoot);
            Group->SetStaticMesh(Asset);
        }
        Group->AddInstances(Pair.Value,false,false,false);
    }
    for (const auto& Item: List(Stage,TEXT("lights")))
    {
        const auto Def=Item->AsObject();
        if (Int(Def,TEXT("level"))==Index && VisibleCells.Contains(Int(Def,TEXT("section")))) Lights.Add(Def);
    }
    const auto& Cells=List(Plan,TEXT("cells"));
    for (const auto& Item: List(Plan,TEXT("gates")))
    {
        const auto Gate=Item->AsObject();
        if (Int(At(Cells,Int(Gate,TEXT("a"))),TEXT("level"))==Index &&
            (VisibleCells.Contains(Int(Gate,TEXT("a"))) || VisibleCells.Contains(Int(Gate,TEXT("b"))))) Hatches.Add(Gate);
    }
    UE_LOG(LogTemp,Display,TEXT("PHX deck.ready | layer %d | %d groups | %d hatches"),
        Layer,Batches.Num(),Hatches.Num());
}

void AFlightDeck::Present(const FString& Key,const FString& Model,const FVector& Location,
                          const FRotator& Angle,const FVector& Scale)
{
    UStaticMesh* Asset=Mesh(Model);
    if (!Asset) return;
    Requested.Add(Key);
    auto& Part=Props.FindOrAdd(Key);
    if (!Part) Part=Attach<UStaticMeshComponent>(GetRootComponent());
    if (Part->GetStaticMesh()!=Asset) Part->SetStaticMesh(Asset);
    Part->SetWorldTransform(FTransform(Angle,Location,Scale));
}

void AFlightDeck::Doors(const Row& Frame)
{
    const auto& Cells=List(Plan,TEXT("cells"));
    const auto& Open=List(Frame,TEXT("openings"));
    const auto& Cars=List(Frame,TEXT("lifts"));
    const int32 AccessMask=Int(Frame,TEXT("access"));
    for (const Row& Gate: Hatches)
    {
        const int32 I=Int(Gate,TEXT("id"));
        const Row To=At(Cells,Int(Gate,TEXT("b")));
        const int32 Room=Int(To,TEXT("room"));
        const int32 Lift=Int(To,TEXT("lift"),-1);
        const bool bBlocked=Room>0 && !(AccessMask&(1<<Room));
        const bool bWaiting=Lift>=0 && FMath::Abs(Value(Cars,Lift)*Unit-Origin.Z)>1.;
        const FString Key=FString::Printf(TEXT("gate%d"),I);
        const FRotator Rot(0,Flag(Gate,TEXT("acrossX"))?0:-90,0);
        const auto Pose=PhoenixProtocol::Hatch(Number(Gate,TEXT("width")),Value(Open,I));
        FVector Pos=Origin+Place(Gate);
        if (Pose.ScaleZ>.003)
        {
            Present(Key,TEXT("hatch"),Pos+FVector(0,0,Pose.Z),Rot,
                FVector(1,Pose.ScaleY,Pose.ScaleZ));
        }
        const TCHAR* Signal=bBlocked?TEXT("denied"):(bWaiting?TEXT("wait"):TEXT("ok"));
        Pos.Z+=116*Unit;
        Present(Key+TEXT("a"),Signal,Pos+Rot.Vector()*(11*Unit),Rot);
        Present(Key+TEXT("b"),Signal,Pos-Rot.Vector()*(11*Unit),Rot);
    }
}

void AFlightDeck::Illuminate(const Row& Frame,const FDeckView& View)
{
    const bool bEmergency=!View.bStudio && Flag(Frame,TEXT("dark"));
    const Row Current=At(List(Plan,TEXT("cells")),Int(Frame,TEXT("cell"),-1));
    const int32 Mood=Int(Current,TEXT("room"))>=9 && !View.bStudio?Int(Frame,TEXT("lamp")):0;
    const FVector Local=View.Feet-Origin;
    const bool bStudio=View.bStudio;
    Fill->SetVisibility(true);
    Fill->SetWorldLocation(View.Feet+FVector(0,0,205)+View.Aim.Vector()*(bStudio?-145.:22.));
    Fill->SetLightColor(bStudio?FLinearColor(.92f,.95f,1):FLinearColor(.56f,.71f,.89f));
    Fill->SetAttenuationRadius(bStudio?620.f:435.f);
    Fill->SetIntensity(bStudio?3.4f:(bEmergency?.51f:.64f));
    if (LampMode==Mood && bDimmed==bEmergency && Layer!=-1 && (Local-LastLightAt).SizeSquared()<FMath::Square(90.)) return;
    bDimmed=bEmergency;
    LampMode=Mood;
    LastLightAt=Local;
    Lights.Sort([Local](const Row& A,const Row& B)
    {
        return (Place(A)-Local).SizeSquared()<(Place(B)-Local).SizeSquared();
    });
    for (int32 I=0;I<Lamps.Num();++I)
    {
        UPointLightComponent* Lamp=Lamps[I];
        if (!Lights.IsValidIndex(I)) {Lamp->SetVisibility(false);continue;}
        const Row& Def=Lights[I];
        const FVector Location=Place(Def);
        const double Radius=Number(Def,TEXT("radius"))*Unit;
        if ((Location-Local).Size()>Radius+1200.) {Lamp->SetVisibility(false);continue;}
        Lamp->SetVisibility(true);
        Lamp->SetWorldLocation(Location+Origin);
        auto Hue=Deck::Color(Text(Def,TEXT("color")));
        if (Mood==1) Hue=Deck::Color(TEXT("ffba78"));
        if (Mood==2) Hue=Deck::Color(TEXT("c396ff"));
        Lamp->SetLightColor(bEmergency ? FLinearColor(1,.15f,.052f) : Hue);
        Lamp->SetIntensity(static_cast<float>(Number(Def,TEXT("energy"))*(bEmergency?.8:1.72)));
        Lamp->SetAttenuationRadius(static_cast<float>(Radius));
    }
}

FVector AFlightDeck::Smooth(const FString& Key,const FVector& Target,float Delta)
{
    FVector& Pos=Positions.FindOrAdd(Key,Target);
    Pos=(Target-Pos).SizeSquared()>FMath::Square(385.) ? Target :
        FMath::VInterpTo(Pos,Target,Delta,18.f);
    return Pos;
}

void AFlightDeck::Soldier(int32 Id,const Row& Person,const Row& Style,const FVector& Location,
                          double Yaw,bool bFitting)
{
    Crew.Add(Id);
    auto& Body=Soldiers.FindOrAdd(Id);
    if (!Body)
    {
        Body=Attach<USkeletalMeshComponent>(GetRootComponent());
        Body->SetSkeletalMesh(BodyMesh);
        Body->SetCollisionEnabled(ECollisionEnabled::NoCollision);
    }
    const FString Tint=Text(Style,TEXT("tint"));
    const FString Suit=Text(Style,TEXT("suit"));
    const FString Signature=Tint+Suit;
    if (!Paint.Contains(Id) || Paint[Id]!=Signature)
    {
        Paint.Add(Id,Signature);
        const auto Slots=Body->GetMaterialSlotNames();
        for (int32 I=0;I<Slots.Num();++I)
        {
            const FString Slot=Slots[I].ToString();
            const bool bStripe=Slot.EndsWith(TEXT("Marine"));
            if (!bStripe && !Slot.EndsWith(TEXT("Porcelain"))) continue;
            const auto Shade=bStripe?(Tint.IsEmpty()?Deck::Color(TEXT("40c5be")):Deck::Color(Tint)):
                (Suit.IsEmpty()?FLinearColor::White:Deck::Color(Suit));
            UMaterialInstanceDynamic* Material=Body->CreateDynamicMaterialInstance(I);
            if (Material)
            {
                const FLinearColor Factor=bStripe?FLinearColor(Shade.R*14+.06f,Shade.G*1.9f+.08f,Shade.B*1.7f+.07f):Shade;
                Material->SetVectorParameterValue(TEXT("baseColorFactor"),Factor);
            }
        }
    }
    const bool bCrouched=!bFitting && Flag(Person,TEXT("crouch"));
    const bool bDown=!bFitting && Flag(Person,TEXT("down"));
    const int32 Gun=Int(Person,TEXT("weapon"),-1);
    const int32 Motion=Int(Person,TEXT("anim"));
    const int32 Clip=PhoenixProtocol::Clip(Motion,Gun,bCrouched,bFitting||bDown);
    const bool bWalk=Motion==1 && !bFitting && !bDown;
    if (!Animation.Contains(Id) || Animation[Id]!=Clip)
    {
        Body->PlayAnimation(Motions[Clip],true);
        Animation.Add(Id,Clip);
    }
    Body->SetPlayRate(bWalk?static_cast<float>(Number(Person,TEXT("speed"),1)):1.f);
    const FVector Scale=FVector::OneVector;
    const FVector Base=Location+FVector(0,0,bDown?31:0);
    const FRotator Facing(bDown?-86:0,-Yaw,0);
    const FQuat Rotation=Facing.Quaternion();
    const FQuat Back=FRotator(0,180,0).Quaternion();
    Body->SetWorldTransform(FTransform(Rotation*Back,Base,Scale));
    const FString Prefix=FString::Printf(TEXT("kit%d/"),Id);
    for (const auto& Piece: List(Style,TEXT("gear")))
    {
        const FString Model=Piece->AsString();
        FVector Socket=Base;
        // The socket offsets are baked in the reference pose. Follow the
        // change in head, chest or pelvis transform from that pose.
        const bool bHead=Model.StartsWith(TEXT("helmet")) || Model.StartsWith(TEXT("optic")) ||
            Model.StartsWith(TEXT("finish")) || Model==TEXT("trim2") || Model==TEXT("job3");
        const bool bBelt=Model.StartsWith(TEXT("rig")) || Model==TEXT("dress2") ||
            (Model.StartsWith(TEXT("job")) && !bHead);
        const FName Bone=bHead?FName(TEXT("Head")):Model==TEXT("job6")?FName(TEXT("Forearm.L")):
            bBelt?FName(TEXT("Hips")):FName(TEXT("Chest"));
        const int32 BoneIndex=Body->GetBoneIndex(Bone);
        FQuat SocketRot=Rotation;
        if (BoneIndex!=INDEX_NONE && !bDown && Body->GetComponentSpaceTransforms().IsValidIndex(BoneIndex))
        {
            FTransform Rest=FTransform::Identity;
            const FReferenceSkeleton& Skeleton=BodyMesh->GetRefSkeleton();
            for (int32 BoneId=BoneIndex;BoneId>=0;BoneId=Skeleton.GetParentIndex(BoneId))
                Rest*=Skeleton.GetRefBonePose()[BoneId];
            const FTransform Move=Rest.Inverse()*Body->GetComponentSpaceTransforms()[BoneIndex];
            if (Move.GetLocation().Size()<180.)
            {
                Socket+=Body->GetComponentTransform().TransformVector(Move.GetLocation());
                SocketRot=Rotation*Back*Move.GetRotation()*Back.Inverse();
            }
        }
        Present(Prefix+Model,Model,Socket,SocketRot.Rotator(),Scale);
    }
    if (!bFitting && !bDown && Gun>=0 && Gun<5)
        Present(Prefix+TEXT("gun"),FString::Printf(TEXT("held%d"),Gun),
            Base+FVector(0,0,(bCrouched?34:61)*Unit),Facing);
}

void AFlightDeck::Equipment(const Row& Battle,const FDeckView& View)
{
    const int32 Gun=Int(Battle,TEXT("weapon"),-1);
    if (!Battle || Gun<0 || Gun>4 || Int(Battle,TEXT("health"))<=0 || View.bThird || View.bStudio) return;
    const bool bBlade=Gun==4;
    FString Model=FString::Printf(TEXT("gun%d"),Gun);
    if (Gun==0 && (Int(Battle,TEXT("mods"))&1)!=0) Model=TEXT("scope");
    if (bBlade && View.bAim) Model=TEXT("guard");
    const double Loading=FMath::Sin(PI*FMath::Clamp(Number(Battle,TEXT("reload"))/1.65,0.,1.));
    const double Focus=View.bAim && !bBlade?1.:0.;
    const double Punch=View.Kick;
    const FRotator Tilt(4*Punch-16*Loading,5*Focus+12*Loading+(bBlade?Punch*48.:0.),35*Loading);
    const FVector Offset(-Punch*3.,-Focus*7.6,Focus*2.7-Loading*3.);
    Present(TEXT("hand"),Model,View.Eye+View.Aim.RotateVector(Offset*Unit),
        (View.Aim.Quaternion()*Tilt.Quaternion()).Rotator());
}

void AFlightDeck::Cull()
{
    for (auto It=Props.CreateIterator();It;++It)
    {
        if (Requested.Contains(It.Key())) continue;
        It.Value()->DestroyComponent();
        Positions.Remove(It.Key());
        It.RemoveCurrent();
    }
    for (auto It=Soldiers.CreateIterator();It;++It)
    {
        if (Crew.Contains(It.Key()))continue;
        It.Value()->DestroyComponent();
        Animation.Remove(It.Key());
        Paint.Remove(It.Key());
        Positions.Remove(FString::Printf(TEXT("crew%d"),It.Key()));
        It.RemoveCurrent();
    }
}

void AFlightDeck::DrawScene(const Row& Frame,const FDeckView& View,float Delta)
{
    const int32 Active=FMath::Clamp(Int(Frame,TEXT("level")),0,5);
    const double DeckZ=FloorZ(Plan,Active);
    const bool bPod=Flag(Frame,TEXT("pod"));
    const bool bCab=PhoenixProtocol::InCabin(bPod,Int(Frame,TEXT("car"),-1),
        Place(Object(Frame,TEXT("feet"))).Z,DeckZ);
    Floor(View.bStudio?-1:(bCab?-1:Active),Frame);
    Origin=FVector(0,0,DeckZ);
    if (bCab) Origin=FVector(FMath::Sign(View.Feet.X)*(bPod?1200.:400.)*Unit,320*-Unit,View.Feet.Z-Unit);
    if (View.bStudio)Origin=View.Feet-FVector(0,0,Unit);
    LevelRoot->SetWorldLocation(Origin);
    Requested.Reset();
    Crew.Reset();
    Illuminate(Frame,View);
    const int32 MyId=Int(Frame,TEXT("id"));
    if (View.bStudio)
    {
        Soldier(MyId,{},Object(Frame,TEXT("fitting")),View.Feet,
            MyId==0?-17:-Int(Object(Frame,TEXT("menu")),TEXT("angle"),24),true);
        Cull();
        return;
    }
    Doors(Frame);
    const Row Battle=Object(Frame,TEXT("battle"));
    for (const auto& Item: List(Frame,TEXT("people")))
    {
        const Row Person=Item->AsObject();
        const int32 Id=Int(Person,TEXT("id"));
        const bool bSelf=Id==MyId;
        if (bSelf && (!View.bThird || Flag(Battle,TEXT("driving")))) continue;
        const FString Tag=FString::Printf(TEXT("crew%d"),Id);
        const FVector Pos=bSelf?View.Feet:Smooth(Tag,Place(Object(Person,TEXT("at"))),Delta);
        Soldier(Id,Person,Object(Person,TEXT("kit")),Pos,bSelf?-View.Aim.Yaw:Number(Person,TEXT("yaw")),false);
    }
    for (const auto& Item: List(Frame,TEXT("things")))
    {
        const Row Thing=Item->AsObject();
        const FString Key=Text(Thing,TEXT("key"));
        const FString Model=Text(Thing,TEXT("model"));
        if (Key==TEXT("vehicle") && Flag(Battle,TEXT("driving")) && !View.bThird) continue;
        const FVector Target=Place(Object(Thing,TEXT("at")));
        const bool bQuick=Model.StartsWith(TEXT("bolt")) || Key.StartsWith(TEXT("fx"));
        const FVector Here=bQuick?Target:Smooth(Key,Target,Delta);
        const FRotator Rotation(-Number(Thing,TEXT("pitch")),-Number(Thing,TEXT("yaw")),0);
        Present(Key,Model,Here,Rotation,FVector(Number(Thing,TEXT("scale"),1)));
    }
    Equipment(Battle,View);
    Cull();
}
