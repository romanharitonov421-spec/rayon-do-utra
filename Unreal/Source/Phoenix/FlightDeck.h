#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "DeckData.h"
#include "FlightDeck.generated.h"

class UglTFRuntimeAsset;
class UAnimSequence;
class USceneComponent;
class UStaticMesh;
class UStaticMeshComponent;
class USkeletalMesh;
class USkeletalMeshComponent;
class UInstancedStaticMeshComponent;
class UPointLightComponent;

struct FDeckView
{
    FVector Feet;
    FVector Eye;
    FRotator Aim;
    bool bThird = false;
    bool bStudio = false;
    bool bAim = false;
    float Kick = 0;
};

// Only the visible deck is instanced. All the decks and all doors continue
// simulating on the host. A moving car carries its own local instance group.
UCLASS()
class PHOENIX_API AFlightDeck : public AActor
{
    GENERATED_BODY()
public:
    AFlightDeck();
    bool Prepare(FString& Error);
    void DrawScene(const Deck::Row& Frame, const FDeckView& View, float Delta);
    Deck::Row Plan;
    FString Problem;

private:
    Deck::Row Stage;
    Deck::Row Catalogue;
    int32 Layer = -100;
    FVector Origin = FVector::ZeroVector;
    FVector LastLightAt = FVector(1.e8,0,0);
    bool bDimmed = false;
    int32 LampMode = -1;
    TArray<int32> VisibleCells;
    TArray<Deck::Row> Lights;
    TArray<Deck::Row> Hatches;
    TSet<FString> Requested;
    TSet<int32> Crew;
    TMap<int32,int32> Animation;
    TMap<int32,FString> Paint;
    TMap<FString,FVector> Positions;

    UPROPERTY() TObjectPtr<UglTFRuntimeAsset> Library;
    UPROPERTY() TObjectPtr<UglTFRuntimeAsset> Guard;
    UPROPERTY() TObjectPtr<USkeletalMesh> BodyMesh;
    UPROPERTY() TArray<TObjectPtr<UAnimSequence>> Motions;
    UPROPERTY() TMap<FString,TObjectPtr<UStaticMesh>> Cache;
    UPROPERTY() TMap<FString,TObjectPtr<UInstancedStaticMeshComponent>> Sections;
    UPROPERTY() TMap<FString,TObjectPtr<UStaticMeshComponent>> Props;
    UPROPERTY() TMap<int32,TObjectPtr<USkeletalMeshComponent>> Soldiers;
    UPROPERTY() TArray<TObjectPtr<UPointLightComponent>> Lamps;
    UPROPERTY() TObjectPtr<UPointLightComponent> Fill;
    UPROPERTY() TObjectPtr<USceneComponent> LevelRoot;

    template<typename Component> Component* Attach(USceneComponent* Parent);
    UStaticMesh* Mesh(const FString& Model);
    void Present(const FString& Key,const FString& Model,const FVector& Location,const FRotator& Angle,
                 const FVector& Scale = FVector::OneVector);
    void Floor(int32 Index,const Deck::Row& Frame);
    void Doors(const Deck::Row& Frame);
    void Illuminate(const Deck::Row& Frame,const FDeckView& View);
    void Soldier(int32 Id,const Deck::Row& Person,const Deck::Row& Style,const FVector& Location,
                 double Yaw,bool bFitting);
    void Equipment(const Deck::Row& Battle,const FDeckView& View);
    void Cull();
    FVector Smooth(const FString& Key,const FVector& Target,float Delta);
};
