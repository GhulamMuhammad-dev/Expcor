// Copyright Epic Games, Inc. All Rights Reserved.

#include "ObjectiveExtractionComponent.h"
#include "ExtractionProgressWidget.h"
#include "Engine/CollisionProfile.h"
#include "GameFramework/Pawn.h"
#include "GameFramework/PlayerController.h"
#include "Blueprint/UserWidget.h"

UObjectiveExtractionComponent::UObjectiveExtractionComponent()
{
	PrimaryComponentTick.bCanEverTick = true;
	PrimaryComponentTick.bStartWithTickEnabled = false;

	// the sphere only visualizes the range: it must never block traces (e.g. the interact trace) or movement
	SetCollisionProfileName(UCollisionProfile::NoCollision_ProfileName);
	SetGenerateOverlapEvents(false);
	SetCanEverAffectNavigation(false);
	bHiddenInGame = true;
	ShapeColor = FColor(0, 200, 255);
	SphereRadius = ExtractionRange;

	ProgressWidgetClass = UExtractionProgressWidget::StaticClass();
}

void UObjectiveExtractionComponent::OnRegister()
{
	Super::OnRegister();

	// keep the visualized sphere in sync with the range
	SetSphereRadius(ExtractionRange, false);
}

#if WITH_EDITOR
void UObjectiveExtractionComponent::PostEditChangeProperty(FPropertyChangedEvent& PropertyChangedEvent)
{
	if (PropertyChangedEvent.GetPropertyName() == GET_MEMBER_NAME_CHECKED(UObjectiveExtractionComponent, ExtractionRange))
	{
		SphereRadius = ExtractionRange;
	}

	Super::PostEditChangeProperty(PropertyChangedEvent);
}
#endif

bool UObjectiveExtractionComponent::IsActorInExtractionRange(const AActor* Actor) const
{
	return IsValid(Actor) && FVector::DistSquared(GetComponentLocation(), Actor->GetActorLocation()) <= FMath::Square(ExtractionRange);
}

float UObjectiveExtractionComponent::GetExtractionProgress() const
{
	return ExtractionDuration > 0.0f ? FMath::Clamp(ElapsedTime / ExtractionDuration, 0.0f, 1.0f) : 1.0f;
}

bool UObjectiveExtractionComponent::StartExtraction(AActor* Extractor)
{
	if (bIsExtracting || !IsActorInExtractionRange(Extractor))
	{
		return false;
	}

	bIsExtracting = true;
	ElapsedTime = 0.0f;
	CurrentExtractor = Extractor;

	CreateWidgetFor(Extractor);
	if (ProgressWidget)
	{
		ProgressWidget->SetProgress(0.0f, ExtractionDuration);
	}

	SetComponentTickEnabled(true);

	OnExtractionStarted.Broadcast(Extractor);
	return true;
}

void UObjectiveExtractionComponent::CancelExtraction()
{
	if (bIsExtracting)
	{
		StopExtraction(false);
	}
}

void UObjectiveExtractionComponent::TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction)
{
	Super::TickComponent(DeltaTime, TickType, ThisTickFunction);

	if (!bIsExtracting)
	{
		SetComponentTickEnabled(false);
		return;
	}

	// the extractor must stay valid and in range the whole time
	if (!IsActorInExtractionRange(CurrentExtractor.Get()))
	{
		StopExtraction(true);
		return;
	}

	ElapsedTime += DeltaTime;

	if (ProgressWidget)
	{
		ProgressWidget->SetProgress(GetExtractionProgress(), ExtractionDuration - ElapsedTime);
	}

	if (ElapsedTime >= ExtractionDuration)
	{
		CompleteExtraction();
	}
}

void UObjectiveExtractionComponent::CompleteExtraction()
{
	AActor* Extractor = CurrentExtractor.Get();

	bIsExtracting = false;
	ElapsedTime = ExtractionDuration;
	CurrentExtractor.Reset();
	SetComponentTickEnabled(false);

	if (ProgressWidget)
	{
		if (!SecretInfoText.IsEmptyOrWhitespace())
		{
			// the widget removes itself after the display time, even if this actor is destroyed
			ProgressWidget->ShowMessage(SecretInfoTitle, SecretInfoText, SecretInfoColor, SecretInfoDisplayTime);
		}
		else
		{
			ProgressWidget->RemoveFromParent();
		}
		ProgressWidget = nullptr;
	}

	OnExtractionCompleted.Broadcast(Extractor);
}

void UObjectiveExtractionComponent::StopExtraction(bool bInterrupted)
{
	AActor* Extractor = CurrentExtractor.Get();

	bIsExtracting = false;
	ElapsedTime = 0.0f;
	CurrentExtractor.Reset();
	SetComponentTickEnabled(false);

	if (ProgressWidget)
	{
		if (bInterrupted && bShowInterruptedMessage)
		{
			ProgressWidget->ShowMessage(InterruptedTitle, InterruptedText, InterruptedColor, InterruptedDisplayTime);
		}
		else
		{
			ProgressWidget->RemoveFromParent();
		}
		ProgressWidget = nullptr;
	}

	OnExtractionCancelled.Broadcast(Extractor);
}

void UObjectiveExtractionComponent::CreateWidgetFor(AActor* Extractor)
{
	if (!ProgressWidgetClass)
	{
		return;
	}

	// only show UI for a locally controlled player
	const APawn* Pawn = Cast<APawn>(Extractor);
	APlayerController* PC = Pawn ? Cast<APlayerController>(Pawn->GetController()) : nullptr;
	if (!PC || !PC->IsLocalController())
	{
		return;
	}

	ProgressWidget = CreateWidget<UExtractionProgressWidget>(PC, ProgressWidgetClass);
	if (ProgressWidget)
	{
		ProgressWidget->AddToViewport(ProgressWidget->ViewportZOrder);
	}
}

void UObjectiveExtractionComponent::EndPlay(const EEndPlayReason::Type EndPlayReason)
{
	// clear a still-running progress ring; messages already handed off clean themselves up
	if (bIsExtracting && ProgressWidget)
	{
		ProgressWidget->RemoveFromParent();
	}
	ProgressWidget = nullptr;
	bIsExtracting = false;

	Super::EndPlay(EndPlayReason);
}
