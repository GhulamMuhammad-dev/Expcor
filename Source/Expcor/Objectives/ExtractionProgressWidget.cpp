// Copyright Epic Games, Inc. All Rights Reserved.

#include "ExtractionProgressWidget.h"
#include "Engine/World.h"
#include "TimerManager.h"
#include "Rendering/DrawElements.h"
#include "Styling/CoreStyle.h"
#include "Fonts/FontMeasure.h"
#include "Framework/Application/SlateApplication.h"
#include "UObject/ConstructorHelpers.h"
#include "Engine/Font.h"

UExtractionProgressWidget::UExtractionProgressWidget(const FObjectInitializer& ObjectInitializer)
	: Super(ObjectInitializer)
{
	// default fonts (engine Roboto asset, so the editor shows a real Font Family), editable in the class defaults
	if (!IsRunningDedicatedServer())
	{
		static ConstructorHelpers::FObjectFinder<UFont> RobotoFont(*UWidget::GetDefaultFontName());
		const UObject* Font = RobotoFont.Object;
		TimerFont = FSlateFontInfo(Font, 22, FName("Bold"));
		LabelFont = FSlateFontInfo(Font, 14, FName("Bold"));
		TitleFont = FSlateFontInfo(Font, 18, FName("Bold"));
		BodyFont = FSlateFontInfo(Font, 15, FName("Regular"));
	}

	// fully rounded disc behind the ring
	DiscBrush.DrawAs = ESlateBrushDrawType::RoundedBox;
	DiscBrush.TintColor = FSlateColor(FLinearColor::White);
	DiscBrush.OutlineSettings.RoundingType = ESlateBrushRoundingType::HalfHeightRadius;
	DiscBrush.OutlineSettings.Width = 0.0f;

	// square boxes by default: change DrawAs / corner radii in the editor for rounded corners
	auto MakeBoxBrush = [](FSlateBrush& Brush)
	{
		Brush.DrawAs = ESlateBrushDrawType::RoundedBox;
		Brush.TintColor = FSlateColor(FLinearColor::White);
		Brush.OutlineSettings.RoundingType = ESlateBrushRoundingType::FixedRadius;
		Brush.OutlineSettings.CornerRadii = FVector4(0.0, 0.0, 0.0, 0.0);
		Brush.OutlineSettings.Width = 0.0f;
	};
	MakeBoxBrush(PanelBrush);
	MakeBoxBrush(LabelBackgroundBrush);
}

void UExtractionProgressWidget::NativeConstruct()
{
	Super::NativeConstruct();

	// purely visual: never block clicks or focus
	SetVisibility(ESlateVisibility::HitTestInvisible);
}

void UExtractionProgressWidget::SetProgress(float InAlpha, float InSecondsRemaining)
{
	Mode = EExtractionWidgetMode::Progress;
	Alpha = FMath::Clamp(InAlpha, 0.0f, 1.0f);
	SecondsRemaining = FMath::Max(InSecondsRemaining, 0.0f);
}

void UExtractionProgressWidget::ShowMessage(const FText& InTitle, const FText& InBody, FLinearColor InTitleColor, float Duration)
{
	Mode = EExtractionWidgetMode::Message;
	MessageTitle = InTitle;
	MessageBody = InBody;
	MessageTitleColor = bOverrideTitleColor ? TitleColorOverride : InTitleColor;
	MessageStartTime = GetWorldTime();
	MessageDuration = FMath::Max(Duration, 0.01f);

	// the widget owns its own lifetime, so it survives the objective actor being destroyed
	if (UWorld* World = GetWorld())
	{
		World->GetTimerManager().SetTimer(RemoveTimer, FTimerDelegate::CreateUObject(this, &UExtractionProgressWidget::RemoveSelf), MessageDuration, false);
	}
}

void UExtractionProgressWidget::RemoveSelf()
{
	Mode = EExtractionWidgetMode::Hidden;
	RemoveFromParent();
}

float UExtractionProgressWidget::GetWorldTime() const
{
	const UWorld* World = GetWorld();
	return World ? World->GetTimeSeconds() : 0.0f;
}

int32 UExtractionProgressWidget::NativePaint(const FPaintArgs& Args, const FGeometry& AllottedGeometry, const FSlateRect& MyCullingRect,
	FSlateWindowElementList& OutDrawElements, int32 LayerId, const FWidgetStyle& InWidgetStyle, bool bParentEnabled) const
{
	int32 MaxLayer = Super::NativePaint(Args, AllottedGeometry, MyCullingRect, OutDrawElements, LayerId, InWidgetStyle, bParentEnabled);

	switch (Mode)
	{
	case EExtractionWidgetMode::Progress:
		PaintProgress(AllottedGeometry, OutDrawElements, MaxLayer + 1);
		MaxLayer += 3;
		break;

	case EExtractionWidgetMode::Message:
		PaintMessage(AllottedGeometry, OutDrawElements, MaxLayer + 1);
		MaxLayer += 3;
		break;

	default:
		break;
	}

	return MaxLayer;
}

void UExtractionProgressWidget::PaintProgress(const FGeometry& Geometry, FSlateWindowElementList& OutDrawElements, int32 LayerId) const
{
	const FVector2f Size = FVector2f(Geometry.GetLocalSize());
	const FVector2f Center(Size.X * ProgressScreenPosition.X, Size.Y * ProgressScreenPosition.Y);
	const float Time = GetWorldTime();

	// backing disc so the ring reads on any background
	const float DiscRadius = RingRadius + RingThickness + DiscPadding;
	if (bShowDisc)
	{
		const FVector2f DiscSize(DiscRadius * 2.0f, DiscRadius * 2.0f);
		FSlateDrawElement::MakeBox(OutDrawElements, LayerId,
			Geometry.ToPaintGeometry(DiscSize, FSlateLayoutTransform(Center - DiscSize * 0.5f)),
			&DiscBrush, ESlateDrawEffect::None, DiscBrush.GetTint(FWidgetStyle()) * DiscColor);
	}

	// ring track
	DrawArc(Geometry, OutDrawElements, LayerId + 1, Center, RingRadius, 0.0f, 1.0f, RingBackgroundColor, RingThickness);

	// filled progress, starting at the top
	if (Alpha > 0.0f)
	{
		DrawArc(Geometry, OutDrawElements, LayerId + 2, Center, RingRadius, 0.0f, bCounterClockwise ? -Alpha : Alpha, RingColor, RingThickness);
	}

	// spinning inner segment for motion
	if (bShowSpinner)
	{
		const float SpinStart = FMath::Fmod(Time * SpinnerSpeed, 1.0f);
		const float SpinnerRadius = RingRadius - RingThickness * 0.5f - SpinnerInset - SpinnerThickness * 0.5f;
		DrawArc(Geometry, OutDrawElements, LayerId + 1, Center, SpinnerRadius, SpinStart, SpinnerLength, SpinnerColor, SpinnerThickness);
	}

	// seconds remaining, inside the ring
	if (bShowTimer)
	{
		FNumberFormattingOptions Format;
		Format.SetUseGrouping(false);
		Format.SetMinimumFractionalDigits(TimerDecimals);
		Format.SetMaximumFractionalDigits(TimerDecimals);
		const FString TimerText = FText::AsNumber(SecondsRemaining, &Format).ToString() + TimerSuffix;
		DrawCenteredText(Geometry, OutDrawElements, LayerId + 2, TimerText, TimerFont, Center, TimerColor);
	}

	// label under the ring
	if (bShowLabel)
	{
		const FString Label = ExtractingLabel.ToString();
		const FVector2f LabelSize = MeasureText(Label, LabelFont);
		const FVector2f LabelCenter = Center + FVector2f(0.0f, DiscRadius + LabelOffset);

		if (bShowLabelBackground)
		{
			const FVector2f BoxSize = LabelSize + FVector2f(LabelPadding) * 2.0f;
			FSlateDrawElement::MakeBox(OutDrawElements, LayerId,
				Geometry.ToPaintGeometry(BoxSize, FSlateLayoutTransform(LabelCenter - BoxSize * 0.5f)),
				&LabelBackgroundBrush, ESlateDrawEffect::None, LabelBackgroundBrush.GetTint(FWidgetStyle()) * LabelBackgroundColor);
		}

		// gentle pulse on the label opacity
		FLinearColor Color = LabelColor;
		if (LabelPulseSpeed > 0.0f)
		{
			const float Pulse = 0.5f + 0.5f * FMath::Sin(Time * LabelPulseSpeed);
			Color.A *= FMath::Lerp(LabelPulseMinOpacity, 1.0f, Pulse);
		}
		DrawCenteredText(Geometry, OutDrawElements, LayerId + 1, Label, LabelFont, LabelCenter, Color);
	}
}

void UExtractionProgressWidget::PaintMessage(const FGeometry& Geometry, FSlateWindowElementList& OutDrawElements, int32 LayerId) const
{
	const FVector2f Size = FVector2f(Geometry.GetLocalSize());
	const FVector2f Center(Size.X * MessageScreenPosition.X, Size.Y * MessageScreenPosition.Y);

	// fade in and out
	float Fade = 1.0f;
	if (MessageFadeTime > 0.0f)
	{
		const float Elapsed = GetWorldTime() - MessageStartTime;
		const float Remaining = MessageDuration - Elapsed;
		Fade = FMath::Clamp(FMath::Min(Elapsed, Remaining) / MessageFadeTime, 0.0f, 1.0f);
	}

	const FString Title = MessageTitle.ToString();
	const FVector2f TitleSize = Title.IsEmpty() ? FVector2f::ZeroVector : MeasureText(Title, TitleFont);
	const TArray<FString> Lines = WrapText(MessageBody.ToString(), BodyFont, MessageMaxWidth);
	const float LineHeight = MeasureText(TEXT("Ag"), BodyFont).Y;

	float ContentWidth = TitleSize.X;
	for (const FString& Line : Lines)
	{
		ContentWidth = FMath::Max(ContentWidth, MeasureText(Line, BodyFont).X);
	}

	float ContentHeight = TitleSize.Y;
	if (Lines.Num() > 0)
	{
		ContentHeight += (Title.IsEmpty() ? 0.0f : TitleGap) + Lines.Num() * LineHeight + (Lines.Num() - 1) * LineSpacing;
	}

	const FVector2f PanelSize(ContentWidth + PanelPadding * 2.0f, ContentHeight + PanelPadding * 2.0f);
	const FVector2f PanelTopLeft = Center - PanelSize * 0.5f;

	// panel background
	FLinearColor Panel = PanelBrush.GetTint(FWidgetStyle()) * PanelColor;
	Panel.A *= Fade;
	FSlateDrawElement::MakeBox(OutDrawElements, LayerId,
		Geometry.ToPaintGeometry(PanelSize, FSlateLayoutTransform(PanelTopLeft)),
		&PanelBrush, ESlateDrawEffect::None, Panel);

	FLinearColor TitleColor = MessageTitleColor;
	TitleColor.A *= Fade;

	// accent bar on top of the panel
	if (bShowAccentBar && AccentBarHeight > 0.0f)
	{
		FSlateDrawElement::MakeBox(OutDrawElements, LayerId + 1,
			Geometry.ToPaintGeometry(FVector2f(PanelSize.X, AccentBarHeight), FSlateLayoutTransform(PanelTopLeft)),
			FCoreStyle::Get().GetBrush("GenericWhiteBox"), ESlateDrawEffect::None, TitleColor);
	}

	// title
	float CursorY = PanelTopLeft.Y + PanelPadding;
	if (!Title.IsEmpty())
	{
		DrawCenteredText(Geometry, OutDrawElements, LayerId + 1, Title, TitleFont, FVector2f(Center.X, CursorY + TitleSize.Y * 0.5f), TitleColor);
		CursorY += TitleSize.Y + TitleGap;
	}

	// body
	FLinearColor Body = BodyColor;
	Body.A *= Fade;
	for (const FString& Line : Lines)
	{
		DrawCenteredText(Geometry, OutDrawElements, LayerId + 1, Line, BodyFont, FVector2f(Center.X, CursorY + LineHeight * 0.5f), Body);
		CursorY += LineHeight + LineSpacing;
	}
}

void UExtractionProgressWidget::DrawArc(const FGeometry& Geometry, FSlateWindowElementList& OutDrawElements, int32 LayerId,
	const FVector2f& Center, float Radius, float StartFraction, float Fraction, const FLinearColor& Color, float Thickness) const
{
	if (Radius <= 0.0f || FMath::IsNearlyZero(Fraction))
	{
		return;
	}

	const int32 Segments = FMath::Max(2, FMath::CeilToInt(FMath::Max(RingSegments, 8) * FMath::Abs(Fraction)));

	TArray<FVector2f> Points;
	Points.Reserve(Segments + 1);

	// angle 0 is the top of the circle, increasing clockwise (a negative Fraction goes counter-clockwise)
	for (int32 i = 0; i <= Segments; ++i)
	{
		const float T = StartFraction + Fraction * (static_cast<float>(i) / Segments);
		const float Angle = -HALF_PI + TWO_PI * T;
		Points.Add(Center + FVector2f(FMath::Cos(Angle), FMath::Sin(Angle)) * Radius);
	}

	FSlateDrawElement::MakeLines(OutDrawElements, LayerId, Geometry.ToPaintGeometry(), Points, ESlateDrawEffect::None, Color, true, Thickness);
}

void UExtractionProgressWidget::DrawCenteredText(const FGeometry& Geometry, FSlateWindowElementList& OutDrawElements, int32 LayerId,
	const FString& Text, const FSlateFontInfo& Font, const FVector2f& Center, const FLinearColor& Color) const
{
	if (Text.IsEmpty())
	{
		return;
	}

	const FVector2f TextSize = MeasureText(Text, Font);
	FSlateDrawElement::MakeText(OutDrawElements, LayerId,
		Geometry.ToPaintGeometry(TextSize, FSlateLayoutTransform(Center - TextSize * 0.5f)),
		Text, Font, ESlateDrawEffect::None, Color);
}

FVector2f UExtractionProgressWidget::MeasureText(const FString& Text, const FSlateFontInfo& Font)
{
	if (!FSlateApplication::IsInitialized())
	{
		return FVector2f(Text.Len() * Font.Size * 0.6f, Font.Size * 1.3f);
	}

	const TSharedRef<FSlateFontMeasure> FontMeasure = FSlateApplication::Get().GetRenderer()->GetFontMeasureService();
	return FVector2f(FontMeasure->Measure(Text, Font));
}

TArray<FString> UExtractionProgressWidget::WrapText(const FString& Text, const FSlateFontInfo& Font, float MaxWidth)
{
	TArray<FString> Result;

	TArray<FString> Paragraphs;
	Text.Replace(TEXT("\r"), TEXT("")).ParseIntoArray(Paragraphs, TEXT("\n"), false);

	for (const FString& Paragraph : Paragraphs)
	{
		TArray<FString> Words;
		Paragraph.ParseIntoArrayWS(Words);

		if (Words.Num() == 0)
		{
			Result.Add(FString());
			continue;
		}

		FString Line;
		for (const FString& Word : Words)
		{
			const FString Candidate = Line.IsEmpty() ? Word : Line + TEXT(" ") + Word;
			if (!Line.IsEmpty() && MeasureText(Candidate, Font).X > MaxWidth)
			{
				Result.Add(Line);
				Line = Word;
			}
			else
			{
				Line = Candidate;
			}
		}
		Result.Add(Line);
	}

	// drop trailing blank lines
	while (Result.Num() > 0 && Result.Last().IsEmpty())
	{
		Result.Pop();
	}

	return Result;
}
