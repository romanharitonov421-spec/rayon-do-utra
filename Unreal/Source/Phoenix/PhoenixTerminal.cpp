#include "PhoenixRunner.h"

#include "Engine/GameViewportClient.h"
#include "Engine/World.h"
#include "Styling/CoreStyle.h"
#include "Widgets/Input/SButton.h"
#include "Widgets/Input/SEditableTextBox.h"
#include "Widgets/Layout/SBorder.h"
#include "Widgets/Layout/SBox.h"
#include "Widgets/Layout/SScrollBox.h"
#include "Widgets/SBoxPanel.h"
#include "Widgets/Text/STextBlock.h"

namespace
{
TSharedRef<STextBlock> Label(const FString& Message,int32 Size,const FLinearColor& Ink,bool bBold=false)
{
    return SNew(STextBlock)
        .Text(FText::FromString(Message))
        .Font(FCoreStyle::GetDefaultFontStyle(bBold?"Bold":"Regular",Size))
        .ColorAndOpacity(Ink)
        .AutoWrapText(true);
}
}

void APhoenixRunner::RemoveMenu()
{
    if (Pane && GetWorld() && GetWorld()->GetGameViewport())
        GetWorld()->GetGameViewport()->RemoveViewportWidgetContent(Pane.ToSharedRef());
    Pane.Reset();
    Entry.Reset();
    PageToken=0;
}

void APhoenixRunner::Submit(int32 Index,int32 Token)
{
    if (Token!=PageToken) return;
    FString Typed=Entry?Entry->GetText().ToString().TrimStartAndEnd():FString();
    Typed.ReplaceInline(TEXT("\n"),TEXT(" "));
    Typed.ReplaceInline(TEXT("\r"),TEXT(" "));
    Link.Order(TEXT("click"),Index,Typed,Token);
}

void APhoenixRunner::Menu(const Deck::Row& Page)
{
    using namespace Deck;
    UGameViewportClient* Viewport=GetWorld()->GetGameViewport();
    if (!Viewport || !Page) return;
    const int32 Token=Int(Page,TEXT("token"));
    const auto PanelColor=Deck::Color(TEXT("0c1a28"));
    const auto Ice=Deck::Color(TEXT("e4f3fc"));
    const auto Mint=Deck::Color(TEXT("60edda"));
    const auto Grey=Deck::Color(TEXT("b0c5d8"));
    const auto Amber=Deck::Color(TEXT("ffbc6e"));
    TSharedRef<SVerticalBox> Stack=SNew(SVerticalBox);
    Stack->AddSlot().AutoHeight().Padding(0,0,0,9)
        [Label(TEXT("ФЕНИКС     /     88-Й КОРПУС"),10,Mint,true)];
    Stack->AddSlot().AutoHeight().Padding(0,0,0,11)
        [Label(Text(Page,TEXT("title")),18,Ice,true)];
    TSharedRef<SScrollBox> ListBox=SNew(SScrollBox).AllowOverscroll(EAllowOverscroll::No);
    Stack->AddSlot().FillHeight(1.f)[ListBox];
    const FString Info=Text(Page,TEXT("info")).TrimEnd();
    if (!Info.IsEmpty())
        ListBox->AddSlot().Padding(0,0,12,15)[Label(Info,11,Grey)];
    const FString Hint=Text(Page,TEXT("input"));
    if (!Hint.IsEmpty())
    {
        ListBox->AddSlot().Padding(0,0,12,4)[Label(Hint,11,Amber,true)];
        ListBox->AddSlot().Padding(0,3,12,11)
        [
            SNew(SBox).MinDesiredHeight(40)
            [
                SAssignNew(Entry,SEditableTextBox)
                .HintText(FText::FromString(Hint))
                .Font(FCoreStyle::GetDefaultFontStyle("Regular",14))
                .SelectAllTextWhenFocused(true)
            ]
        ];
    }
    const auto& Actions=List(Page,TEXT("actions"));
    for (int32 I=0;I<Actions.Num();++I)
    {
        const auto Caption=Actions[I]->AsString();
        ListBox->AddSlot().Padding(0,0,12,5)
        [
            SNew(SButton)
            .HAlign(HAlign_Fill)
            .ContentPadding(FMargin(13,9))
            .ButtonColorAndOpacity(I==0 ? Deck::Color(TEXT("225860")):Deck::Color(TEXT("1e394d")))
            .OnClicked_Lambda([Weak=TWeakObjectPtr<APhoenixRunner>(this),Token,I](){
                if (Weak.IsValid()) Weak->Submit(I,Token);
                return FReply::Handled();
            })
            [Label(Caption,11,Ice,true)]
        ];
    }
    if (Int(Link.State,TEXT("id"))>0)
    {
        Stack->AddSlot().AutoHeight().Padding(0,12,0,0)
        [
            SNew(SButton)
            .HAlign(HAlign_Center)
            .ContentPadding(FMargin(11,10))
            .ButtonColorAndOpacity(Deck::Color(TEXT("25374b")))
            .OnClicked_Lambda([Weak=TWeakObjectPtr<APhoenixRunner>(this)](){
                if (Weak.IsValid()) Weak->Link.Order(TEXT("close"));
                return FReply::Handled();
            })
            [Label(TEXT("ЗАКРЫТЬ     /     TAB"),10,Ice,true)]
        ];
    }
    FVector2D Resolution;
    Viewport->GetViewportSize(Resolution);
    const float Width=FMath::Clamp(static_cast<float>(Resolution.X)*.41f,370.f,560.f);
    Pane=SNew(SBox)
        .HAlign(HAlign_Right)
        .VAlign(VAlign_Fill)
        .Visibility(EVisibility::SelfHitTestInvisible)
        .Padding(FMargin(12,24))
        [
            SNew(SBox).WidthOverride(Width)
            [
                SNew(SBorder)
                .BorderImage(FCoreStyle::Get().GetBrush(TEXT("WhiteBrush")))
                .BorderBackgroundColor(PanelColor)
                .Padding(FMargin(22,20))
                [Stack]
            ]
        ];
    PageToken=Token;
    Viewport->AddViewportWidgetContent(Pane.ToSharedRef(),20);
}
