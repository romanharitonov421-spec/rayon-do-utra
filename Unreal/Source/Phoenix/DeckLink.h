#pragma once

#include "CoreMinimal.h"
#include "DeckData.h"
#include "HAL/PlatformProcess.h"

class FSocket;
class ISocketSubsystem;

// Owns the client endpoint; each line is one complete UTF-8 message.
class FDeckLink
{
public:
    ~FDeckLink();
    void Start();
    void Tick();
    void Stop();
    void Order(const FString& Op,int32 Index=0,const FString& Value=FString(),int32 Token=0);
    void Move(float Forward,float Strafe,float Heading,float Pitch,int32 Buttons);
    Deck::Row State;
    FString Error;
    FString Progress;
    bool Ready() const { return State.IsValid() && Error.IsEmpty(); }

private:
    FSocket* Socket=nullptr;
    ISocketSubsystem* Network=nullptr;
    FProcHandle Process;
    PhoenixProtocol::Decoder Inbox;
    TArray<uint8> Outbox;
    FString Address;
    FString HostDir;
    uint32 ServerPid=0;
    FString Identity;
    FString Invitation;
    int32 Port=24883;
    double Started=0;
    double Attempt=0;
    double LastPacket=0;
    double LastWrite=0;
    bool bHello=false;
    bool bLocalOwner=false;
    void Open();
    void CloseSocket();
    void Queue(const Deck::Row& Data);
    void Drain();
};
