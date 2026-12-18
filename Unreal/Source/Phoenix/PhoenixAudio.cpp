#include "PhoenixRunner.h"

#include "Components/AudioComponent.h"
#include "FlightDeck.h"
#include "Kismet/GameplayStatics.h"
#include "Sound/SoundWaveProcedural.h"

using namespace Deck;

// One-shot screen-space feedback. No ambient track or engine sound bank required.
void APhoenixRunner::PlayEffect(const FString& Key,float Volume)
{
    if (bQuiet) return;
    if (!Sounds.Contains(Key))
    {
        const FString FileName=Content(TEXT("Effects"))/(Key+TEXT(".pcm"));
        TArray<uint8> Samples;
        if (!FFileHelper::LoadFileToArray(Samples,*FileName) || Samples.Num()>48000 || Samples.Num()%2!=0)
        {
            UE_LOG(LogTemp,Warning,TEXT("PHX effect.missing | %s"),*Key);
            Samples.Reset();
        }
        Sounds.Add(Key,MoveTemp(Samples));
    }
    const auto& Data=Sounds[Key];
    if (Data.IsEmpty())return;
    USoundWaveProcedural* Wave=NewObject<USoundWaveProcedural>(this);
    Wave->SetSampleRate(24000,false);
    Wave->NumChannels=1;
    Wave->Duration=static_cast<float>(Data.Num())/48000.f;
    Wave->bLooping=false;
    Wave->QueueAudio(Data.GetData(),Data.Num());
    if (UAudioComponent* Component=UGameplayStatics::SpawnSound2D(this,Wave,Volume))
        Component->StopDelayed(Wave->Duration+.05f);
}

void APhoenixRunner::Listen()
{
    const Row& S=Link.State;
    const int32 Serial=Int(S,TEXT("number"));
    if (Serial==LastSoundFrame)return;
    const bool bFirst=LastSoundFrame<0;
    LastSoundFrame=Serial;
    const FVector Pos=Place(Object(S,TEXT("feet")));
    const int32 Token=Int(Object(S,TEXT("menu")),TEXT("token"));
    if (!bFirst && LastMenu!=Token) PlayEffect(TEXT("switch"),.29f);
    LastMenu=Token;
    const bool bInTransit=Flag(S,TEXT("pod")) || (Int(S,TEXT("car"),-1)>=0 &&
        FMath::Abs(Pos.Z-FloorZ(Ship->Plan,Int(S,TEXT("level")))-Unit)>1);
    if (bTransit!=bInTransit) PlayEffect(TEXT("lift"),.42f);
    bTransit=bInTransit;
    const Row Fight=Object(S,TEXT("battle"));
    if (bFirst || !Flag(S,TEXT("moving")) || bTransit || Flag(Fight,TEXT("driving"))) LastStep=Pos;
    if ((Pos-LastStep).SizeSquared2D()>FMath::Square(124.))
    {
        LastStep=Pos;
        PlayEffect(TEXT("step"),.29f);
    }
    const int32 Effect=Int(Fight,TEXT("fx"));
    if (Effect>0 && LastEffect!=Effect)
    {
        const auto Feedback=Text(Fight,TEXT("feedback"));
        if (Feedback==TEXT("Fire")) PlayEffect(Int(Fight,TEXT("weapon"))==4?TEXT("blade"):TEXT("fire"),.51f);
        if (Feedback==TEXT("Reload")) PlayEffect(TEXT("cell"),.4f);
        if (Feedback==TEXT("Hurt") || Feedback==TEXT("Hit") || Feedback==TEXT("Critical") || Feedback==TEXT("Kill"))
            PlayEffect(TEXT("impact"),.4f);
    }
    LastEffect=Effect;
    const auto& Gaps=List(S,TEXT("openings"));
    const auto& Gates=List(Ship->Plan,TEXT("gates"));
    if (LastGates.Num()!=Gaps.Num()) LastGates.Init(-1,Gaps.Num());
    bool bClank=false;
    for (int32 I=0;I<Gaps.Num();++I)
    {
        const int32 NewGap=static_cast<int32>(Value(Gaps,I));
        if ((LastGates[I]==0 && NewGap>0) || (LastGates[I]==100 && NewGap<100))
        {
            const auto Gate=At(Gates,I);
            const auto Cell=At(List(Ship->Plan,TEXT("cells")),Int(Gate,TEXT("a")));
            if (Int(Cell,TEXT("level"))==Int(S,TEXT("level")) &&
                (Place(Gate)-Pos).SizeSquared2D()<FMath::Square(735.)) bClank=true;
        }
        LastGates[I]=NewGap;
    }
    if (bClank) PlayEffect(TEXT("hatch"),.44f);
}
