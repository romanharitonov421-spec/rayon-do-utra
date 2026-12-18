#pragma once

#include "CoreMinimal.h"
#include "FlightProtocol.h"
#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"

namespace Deck
{
using Row = TSharedPtr<FJsonObject>;
using Values = TArray<TSharedPtr<FJsonValue>>;
inline constexpr double Unit = PhoenixProtocol::UnitCm;
inline FString Content(const TCHAR* Name)
{
    return FPaths::ConvertRelativePathToFull(FPaths::ProjectContentDir() / TEXT("FlightDeck") / Name);
}
inline Row Parse(const FString& Source)
{
    Row Data;
    const auto Reader = TJsonReaderFactory<>::Create(Source);
    if (!FJsonSerializer::Deserialize(Reader, Data)) return {};
    return Data;
}
inline Row File(const TCHAR* Name)
{
    FString Str;
    if (!FFileHelper::LoadFileToString(Str, *Content(Name))) return {};
    return Parse(Str);
}
inline Row Object(const Row& Data, const TCHAR* Key)
{
    const Row* Found = nullptr;
    return Data && Data->TryGetObjectField(Key, Found) && Found ? *Found : Row{};
}
inline const Values& List(const Row& Data, const TCHAR* Key)
{
    const Values* Found = nullptr;
    static const Values Empty;
    return Data && Data->TryGetArrayField(Key, Found) && Found ? *Found : Empty;
}
inline Row At(const Values& Array, int32 I)
{
    return Array.IsValidIndex(I) && Array[I].IsValid() ? Array[I]->AsObject() : Row{};
}
inline double Number(const Row& Data, const TCHAR* Key, double Default = 0.)
{
    double V = 0;
    return Data && Data->TryGetNumberField(Key,V) && FMath::IsFinite(V) ? V : Default;
}
inline int32 Int(const Row& Data, const TCHAR* Key, int32 Default = 0)
{
    return static_cast<int32>(Number(Data,Key,Default));
}
inline bool Flag(const Row& Data, const TCHAR* Key)
{
    bool V = false;
    return Data && Data->TryGetBoolField(Key,V) && V;
}
inline FString Text(const Row& Data, const TCHAR* Key)
{
    FString V;
    if (Data) Data->TryGetStringField(Key,V);
    return V;
}
inline FVector Place(const Row& Data)
{
    const auto P=PhoenixProtocol::ToEngine(Number(Data,TEXT("x")),Number(Data,TEXT("y")),Number(Data,TEXT("z")));
    return FVector(P.X,P.Y,P.Z);
}
inline double Value(const Values& Array, int32 I, double Fallback = 0)
{
    return Array.IsValidIndex(I) && Array[I].IsValid() ? Array[I]->AsNumber() : Fallback;
}
inline double FloorZ(const Row& Plan,int32 Level)
{
    return Value(List(Plan,TEXT("stops")),Level)*Unit;
}
inline FLinearColor Color(const FString& Hex)
{
    return FLinearColor::FromSRGBColor(FColor::FromHex(Hex));
}
}
