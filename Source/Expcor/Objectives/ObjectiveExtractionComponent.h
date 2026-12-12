// Copyright Epic Games, Inc. All Rights Reserved.

#pragma once

#include "CoreMinimal.h"
#include "Components/SphereComponent.h"
#include "ObjectiveExtractionComponent.generated.h"

class UExtractionProgressWidget;

DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FOnExtractionEvent, AActor*, Extractor);

/**
 *  Timed, range-limited extraction for an objective.
 *  The sphere shows the extraction range in the editor viewport (it has no collision).
 *  Call StartExtraction when the player interacts. The extractor must stay inside the range
 *  until the timer finishes. Leaving the range cancels the extraction and resets the timer.
 *  On completion the optional secret info text is shown on screen, then OnExtractionCompleted fires.
 */
UCLASS(ClassGroup=(Expcor), meta=(BlueprintSpawnableComponent, DisplayName="Objective Extraction"))
class UObjectiveExtractionComponent : public USphereComponent
{
	GENERATED_BODY()

public:

	UObjectiveExtractionComponent();

	/** How long the extractor must stay in range, in seconds */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction", meta=(ClampMin=0.1, Units="s"))
	float ExtractionDuration = 5.0f;

	/** Maximum distance from this component the extractor may move before the extraction is cancelled */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction", meta=(ClampMin=10, Units="cm"))
	float ExtractionRange = 400.0f;

	/** Title of the panel shown after a successful extraction */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|Secret Info")
	FText SecretInfoTitle = NSLOCTEXT("Extraction", "SecretInfoTitle", "INTEL RECOVERED");

	/** Secret info shown on screen after a successful extraction. Leave empty to show nothing. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|Secret Info", meta=(MultiLine=true))
	FText SecretInfoText;

	/** How long the secret info stays on screen */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|Secret Info", meta=(ClampMin=0.1, Units="s"))
	float SecretInfoDisplayTime = 3.0f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|Secret Info")
	FLinearColor SecretInfoColor = FLinearColor(0.0f, 0.85f, 1.0f, 1.0f);

	/** Show a short "interrupted" message when the extractor leaves the range */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|Interrupted")
	bool bShowInterruptedMessage = true;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|Interrupted", meta=(EditCondition="bShowInterruptedMessage"))
	FText InterruptedTitle = NSLOCTEXT("Extraction", "InterruptedTitle", "EXTRACTION INTERRUPTED");

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|Interrupted", meta=(EditCondition="bShowInterruptedMessage"))
	FText InterruptedText = NSLOCTEXT("Extraction", "InterruptedText", "You left the extraction range.");

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|Interrupted", meta=(EditCondition="bShowInterruptedMessage", ClampMin=0.1, Units="s"))
	float InterruptedDisplayTime = 1.5f;

	/** Title and accent bar color of the interrupted message */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|Interrupted", meta=(EditCondition="bShowInterruptedMessage"))
	FLinearColor InterruptedColor = FLinearColor(1.0f, 0.25f, 0.2f, 1.0f);

	/** Widget used for the progress ring and messages. Can be a Widget Blueprint subclass to restyle it. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category="Extraction|UI")
	TSubclassOf<UExtractionProgressWidget> ProgressWidgetClass;

	/** Fired when an extraction begins */
	UPROPERTY(BlueprintAssignable, Category="Extraction")
	FOnExtractionEvent OnExtractionStarted;

	/** Fired when the extractor leaves the range (or becomes invalid) before the timer finishes */
	UPROPERTY(BlueprintAssignable, Category="Extraction")
	FOnExtractionEvent OnExtractionCancelled;

	/** Fired when the timer finishes with the extractor still in range */
	UPROPERTY(BlueprintAssignable, Category="Extraction")
	FOnExtractionEvent OnExtractionCompleted;

	/** Starts extracting. Returns false if already extracting, the extractor is invalid, or it is out of range. */
	UFUNCTION(BlueprintCallable, Category="Extraction")
	bool StartExtraction(AActor* Extractor);

	/** Stops the current extraction and resets the timer */
	UFUNCTION(BlueprintCallable, Category="Extraction")
	void CancelExtraction();

	UFUNCTION(BlueprintPure, Category="Extraction")
	bool IsExtracting() const { return bIsExtracting; }

	/** 0 to 1 progress of the current extraction */
	UFUNCTION(BlueprintPure, Category="Extraction")
	float GetExtractionProgress() const;

	UFUNCTION(BlueprintPure, Category="Extraction")
	bool IsActorInExtractionRange(const AActor* Actor) const;

	virtual void TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction) override;

protected:

	virtual void OnRegister() override;
	virtual void EndPlay(const EEndPlayReason::Type EndPlayReason) override;

#if WITH_EDITOR
	virtual void PostEditChangeProperty(FPropertyChangedEvent& PropertyChangedEvent) override;
#endif

private:

	void CompleteExtraction();
	void StopExtraction(bool bInterrupted);
	void CreateWidgetFor(AActor* Extractor);

	UPROPERTY(Transient)
	TObjectPtr<UExtractionProgressWidget> ProgressWidget;

	TWeakObjectPtr<AActor> CurrentExtractor;

	float ElapsedTime = 0.0f;
	bool bIsExtracting = false;
};
