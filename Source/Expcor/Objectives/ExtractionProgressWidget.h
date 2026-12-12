// Copyright Epic Games, Inc. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "Blueprint/UserWidget.h"
#include "Styling/SlateBrush.h"
#include "Fonts/SlateFontInfo.h"
#include "ExtractionProgressWidget.generated.h"

/** What the extraction widget is currently drawing */
UENUM(BlueprintType)
enum class EExtractionWidgetMode : uint8
{
	Hidden,
	Progress,
	Message
};

/**
 *  Full-screen, code-drawn extraction UI.
 *  Progress mode: a circular progress ring with a spinner, the seconds remaining and an "EXTRACTING" label.
 *  Message mode: a titled text panel (e.g. secret info) that removes itself after a set duration.
 *  Needs no widget designer layout: everything is painted in NativePaint.
 *
 *  Every visual setting is exposed under "Style". To restyle it, create a Widget Blueprint
 *  with this class as its parent, change the Class Defaults, and set it as the
 *  Progress Widget Class on the Objective Extraction component.
 */
UCLASS(Blueprintable)
class UExtractionProgressWidget : public UUserWidget
{
	GENERATED_BODY()

public:

	UExtractionProgressWidget(const FObjectInitializer& ObjectInitializer);

	/** Switches to progress mode and updates the ring */
	UFUNCTION(BlueprintCallable, Category="Extraction")
	void SetProgress(float InAlpha, float InSecondsRemaining);

	/** Switches to message mode. The widget removes itself from the screen after Duration seconds. */
	UFUNCTION(BlueprintCallable, Category="Extraction")
	void ShowMessage(const FText& InTitle, const FText& InBody, FLinearColor InTitleColor, float Duration);

	// ---------------------------------------------------------------- Layout

	/** Ring center, as a fraction of the screen size (0,0 = top left, 1,1 = bottom right) */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Layout")
	FVector2D ProgressScreenPosition = FVector2D(0.5, 0.68);

	/** Message panel center, as a fraction of the screen size */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Layout")
	FVector2D MessageScreenPosition = FVector2D(0.5, 0.25);

	/** Z order used when the widget is added to the viewport */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Layout")
	int32 ViewportZOrder = 10;

	// ---------------------------------------------------------------- Ring

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Ring", meta=(ClampMin=10))
	float RingRadius = 56.0f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Ring", meta=(ClampMin=1))
	float RingThickness = 7.0f;

	/** Color of the filled part of the ring */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Ring")
	FLinearColor RingColor = FLinearColor(0.0f, 0.85f, 1.0f, 1.0f);

	/** Color of the empty ring track */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Ring")
	FLinearColor RingBackgroundColor = FLinearColor(1.0f, 1.0f, 1.0f, 0.15f);

	/** Number of line segments in a full circle. Higher is smoother. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Ring", meta=(ClampMin=8, ClampMax=360))
	int32 RingSegments = 72;

	/** Fill the ring counter-clockwise instead of clockwise */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Ring")
	bool bCounterClockwise = false;

	// ---------------------------------------------------------------- Disc (backing circle behind the ring)

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Disc")
	bool bShowDisc = true;

	/** Brush for the backing disc. Defaults to a fully rounded box. Can use a texture or material. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Disc", meta=(EditCondition="bShowDisc"))
	FSlateBrush DiscBrush;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Disc", meta=(EditCondition="bShowDisc"))
	FLinearColor DiscColor = FLinearColor(0.0f, 0.0f, 0.0f, 0.65f);

	/** Extra radius of the disc beyond the outer edge of the ring */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Disc", meta=(EditCondition="bShowDisc"))
	float DiscPadding = 6.0f;

	// ---------------------------------------------------------------- Spinner

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Spinner")
	bool bShowSpinner = true;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Spinner", meta=(EditCondition="bShowSpinner"))
	FLinearColor SpinnerColor = FLinearColor(0.0f, 0.85f, 1.0f, 0.6f);

	/** Rotation speed in turns per second. Negative spins the other way. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Spinner", meta=(EditCondition="bShowSpinner"))
	float SpinnerSpeed = 0.8f;

	/** Length of the spinning segment, as a fraction of a full circle */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Spinner", meta=(EditCondition="bShowSpinner", ClampMin=0.01, ClampMax=1.0))
	float SpinnerLength = 0.18f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Spinner", meta=(EditCondition="bShowSpinner", ClampMin=1))
	float SpinnerThickness = 3.0f;

	/** Gap between the inner edge of the ring and the spinner */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Spinner", meta=(EditCondition="bShowSpinner"))
	float SpinnerInset = 6.0f;

	// ---------------------------------------------------------------- Timer text (inside the ring)

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Timer")
	bool bShowTimer = true;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Timer", meta=(EditCondition="bShowTimer"))
	FSlateFontInfo TimerFont;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Timer", meta=(EditCondition="bShowTimer"))
	FLinearColor TimerColor = FLinearColor::White;

	/** Digits after the decimal point */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Timer", meta=(EditCondition="bShowTimer", ClampMin=0, ClampMax=3))
	int32 TimerDecimals = 1;

	/** Text added after the number, e.g. "s" */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Timer", meta=(EditCondition="bShowTimer"))
	FString TimerSuffix = TEXT("s");

	// ---------------------------------------------------------------- Label (under the ring)

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label")
	bool bShowLabel = true;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel"))
	FText ExtractingLabel = NSLOCTEXT("Extraction", "Extracting", "EXTRACTING...");

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel"))
	FSlateFontInfo LabelFont;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel"))
	FLinearColor LabelColor = FLinearColor(0.0f, 0.85f, 1.0f, 1.0f);

	/** Gap between the bottom of the disc and the label center */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel"))
	float LabelOffset = 18.0f;

	/** Background box behind the label */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel"))
	bool bShowLabelBackground = true;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel && bShowLabelBackground"))
	FSlateBrush LabelBackgroundBrush;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel && bShowLabelBackground"))
	FLinearColor LabelBackgroundColor = FLinearColor(0.0f, 0.0f, 0.0f, 0.65f);

	/** Horizontal (X) and vertical (Y) padding around the label text */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel && bShowLabelBackground"))
	FVector2D LabelPadding = FVector2D(12.0, 4.0);

	/** Pulse speed of the label opacity. 0 disables the pulse. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel", ClampMin=0))
	float LabelPulseSpeed = 6.0f;

	/** Lowest opacity multiplier reached by the pulse */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Label", meta=(EditCondition="bShowLabel", ClampMin=0, ClampMax=1))
	float LabelPulseMinOpacity = 0.4f;

	// ---------------------------------------------------------------- Message panel

	/** Brush for the message panel background. Can use a texture, material or rounded corners. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message")
	FSlateBrush PanelBrush;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message")
	FLinearColor PanelColor = FLinearColor(0.0f, 0.0f, 0.0f, 0.65f);

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message")
	FSlateFontInfo TitleFont;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message")
	FSlateFontInfo BodyFont;

	/** Color of the body text. The title color comes from the extraction component (Secret Info Color / Interrupted Color). */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message")
	FLinearColor BodyColor = FLinearColor::White;

	/** Use this title color instead of the one passed by the extraction component */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message")
	bool bOverrideTitleColor = false;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message", meta=(EditCondition="bOverrideTitleColor"))
	FLinearColor TitleColorOverride = FLinearColor::White;

	/** Maximum width of the body text before it wraps */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message", meta=(ClampMin=100))
	float MessageMaxWidth = 820.0f;

	/** Space between the panel edge and the text */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message", meta=(ClampMin=0))
	float PanelPadding = 22.0f;

	/** Space between the title and the body */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message", meta=(ClampMin=0))
	float TitleGap = 12.0f;

	/** Extra space between body lines */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message", meta=(ClampMin=0))
	float LineSpacing = 6.0f;

	/** Colored bar along the top of the panel, in the title color */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message")
	bool bShowAccentBar = true;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message", meta=(EditCondition="bShowAccentBar", ClampMin=0))
	float AccentBarHeight = 3.0f;

	/** Fade in / fade out time of the message panel. 0 disables fading. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Style|Message", meta=(ClampMin=0, Units="s"))
	float MessageFadeTime = 0.25f;

protected:

	virtual void NativeConstruct() override;

	virtual int32 NativePaint(const FPaintArgs& Args, const FGeometry& AllottedGeometry, const FSlateRect& MyCullingRect,
		FSlateWindowElementList& OutDrawElements, int32 LayerId, const FWidgetStyle& InWidgetStyle, bool bParentEnabled) const override;

private:

	void PaintProgress(const FGeometry& Geometry, FSlateWindowElementList& OutDrawElements, int32 LayerId) const;
	void PaintMessage(const FGeometry& Geometry, FSlateWindowElementList& OutDrawElements, int32 LayerId) const;

	void DrawArc(const FGeometry& Geometry, FSlateWindowElementList& OutDrawElements, int32 LayerId,
		const FVector2f& Center, float Radius, float StartFraction, float Fraction, const FLinearColor& Color, float Thickness) const;

	void DrawCenteredText(const FGeometry& Geometry, FSlateWindowElementList& OutDrawElements, int32 LayerId,
		const FString& Text, const FSlateFontInfo& Font, const FVector2f& Center, const FLinearColor& Color) const;

	static FVector2f MeasureText(const FString& Text, const FSlateFontInfo& Font);
	static TArray<FString> WrapText(const FString& Text, const FSlateFontInfo& Font, float MaxWidth);

	float GetWorldTime() const;

	void RemoveSelf();

	EExtractionWidgetMode Mode = EExtractionWidgetMode::Hidden;

	float Alpha = 0.0f;
	float SecondsRemaining = 0.0f;

	FText MessageTitle;
	FText MessageBody;
	FLinearColor MessageTitleColor = FLinearColor::White;
	float MessageStartTime = 0.0f;
	float MessageDuration = 0.0f;

	FTimerHandle RemoveTimer;
};
