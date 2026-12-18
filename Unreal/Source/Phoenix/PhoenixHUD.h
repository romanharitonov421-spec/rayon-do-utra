#pragma once

#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "DeckData.h"
#include "PhoenixHUD.generated.h"

class APhoenixRunner;

UCLASS()
class PHOENIX_API APhoenixHUD : public AHUD
{
    GENERATED_BODY()
public:
    virtual void DrawHUD() override;
private:
    float UnitScale=1;
    float W=1440;
    float H=810;
    UPROPERTY(Transient) TObjectPtr<APhoenixRunner> Pilot;
    void Block(float X,float Y,float Width,float Height,FLinearColor Ink);
    void LineAt(float X,float Y,float X2,float Y2,FLinearColor Ink,float Weight=1);
    void Caption(const FString& String,float X,float Y,float Size,FLinearColor Ink,
                 float Limit=0,bool bCenter=false);
    void Meter(float X,float Y,float Width,double Progress,FLinearColor Ink);
    void Labels(const Deck::Row& Frame);
    void Duty(const Deck::Row& Frame);
    void Combat(const Deck::Row& Battle);
    void Chart(const Deck::Row& Frame);
    void Help();
};
