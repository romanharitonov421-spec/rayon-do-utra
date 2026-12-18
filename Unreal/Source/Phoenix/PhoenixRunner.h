#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "GameFramework/Pawn.h"
#include "DeckLink.h"
#include "PhoenixRunner.generated.h"

class AFlightDeck;
class UCameraComponent;
class APlayerController;
class SEditableTextBox;
class SWidget;

UCLASS()
class PHOENIX_API APhoenixMode : public AGameModeBase
{
    GENERATED_BODY()
public:
    APhoenixMode();
    virtual void InitGame(const FString& MapName,const FString& Options,FString& ErrorMessage) override;
};

UCLASS()
class PHOENIX_API APhoenixRunner : public APawn
{
    GENERATED_BODY()
public:
    APhoenixRunner();
    virtual void BeginPlay() override;
    virtual void EndPlay(const EEndPlayReason::Type Reason) override;
    virtual void Tick(float DeltaSeconds) override;
    UPROPERTY() TObjectPtr<AFlightDeck> Ship;
    UPROPERTY() TObjectPtr<UCameraComponent> Eyes;
    FDeckLink Link;
    float Heading=90.f;
    float Pitch=0.f;
    bool bMinimal=false;
    bool bThird=false;
    int32 ChartLevel=1;
    int32 ChartOffset=0;
    float ChartZoom=1;
    bool bChart=false;
    bool bHelp=false;
    int32 ClickX=-1;
    int32 ClickY=-1;
    bool bClicked=false;
    void Choose(const FString& Goal);

private:
    TSharedPtr<SWidget> Pane;
    TSharedPtr<SEditableTextBox> Entry;
    int32 PageToken=0;
    int32 Revision=-1;
    int32 LastFx=0;
    int32 PreviousButtons=0;
    int32 SavedFeed=0;
    float ToNextMove=0;
    float Kick=0;
    float Arm=0;
    bool bInvert=false;
    bool bAim=false;
    bool bCursor=false;
    bool bSmoke=false;
    bool bQuiet=false;
    bool bTransit=false;
    int32 LastSoundFrame=-1;
    int32 LastEffect=0;
    int32 LastMenu=-1;
    FVector LastStep=FVector::ZeroVector;
    TMap<FString,TArray<uint8>> Sounds;
    TArray<int32> LastGates;
    void PlayEffect(const FString& Key,float Volume);
    void Listen();
    double Boot=0;
    int32 SmokeStep=0;
    double NextStep=0;
    FVector Feet=FVector::ZeroVector;

    void Submit(int32 Index,int32 Token);
    void Menu(const Deck::Row& Page);
    void RemoveMenu();
    void Cursor(APlayerController* PC,bool bOn);
    void Controls(APlayerController* PC,float Delta);
    void Observe(APlayerController* PC);
    void Camera(float Delta);
    void Smoke();
};
