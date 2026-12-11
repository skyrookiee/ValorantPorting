#include "ValorantPortingEditor.h"

#include "Animation/AnimLinkableElement.h"
#include "Animation/AnimMontage.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/CollisionProfile.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "GameFramework/Actor.h"
#include "Modules/ModuleManager.h"
#include "PhysicsEngine/BodySetup.h"
#include "PhysicsEngine/ConvexElem.h"
#include "RawIndexBuffer.h"
#include "Rendering/PositionVertexBuffer.h"
#include "StaticMeshResources.h"

namespace
{
    int32 AddConvexElement(UBodySetup* Body, const TArray<FVector>& Vertices, const TArray<int32>& Indices)
    {
        if (Body == nullptr || Vertices.Num() < 4 || Indices.Num() < 12 || Indices.Num() % 3 != 0)
        {
            return 0;
        }

        FKConvexElem Element;
        Element.VertexData = Vertices;
        Element.IndexData = Indices;
        Element.UpdateElemBox();
        Body->AggGeom.ConvexElems.Add(Element);
        return 1;
    }
}

int32 UValorantPortingEditorLibrary::ApplyCollisionFromHullMesh(UStaticMesh* Mesh, UStaticMesh* HullMesh,
    bool bClearExistingCollision)
{
    if (Mesh == nullptr || HullMesh == nullptr)
    {
        return 0;
    }

    const FStaticMeshRenderData* RenderData = HullMesh->GetRenderData();
    if (RenderData == nullptr || RenderData->LODResources.Num() == 0)
    {
        return 0;
    }

    const FStaticMeshLODResources& LOD = RenderData->LODResources[0];
    const FPositionVertexBuffer& Positions = LOD.VertexBuffers.PositionVertexBuffer;
    TArray<FVector> Vertices;
    Vertices.Reserve(Positions.GetNumVertices());
    for (uint32 Index = 0; Index < Positions.GetNumVertices(); ++Index)
    {
        const FVector3f Position = Positions.VertexPosition(Index);
        Vertices.Add(FVector(Position.X, Position.Y, Position.Z));
    }

    TArray<uint32> RawIndices;
    LOD.IndexBuffer.GetCopy(RawIndices);
    TArray<int32> Indices;
    Indices.Reserve(RawIndices.Num());
    for (const uint32 Index : RawIndices)
    {
        Indices.Add(static_cast<int32>(Index));
    }

    return AddConvexCollision(Mesh, Vertices, Indices, bClearExistingCollision);
}

int32 UValorantPortingEditorLibrary::AddConvexCollision(UStaticMesh* Mesh, const TArray<FVector>& Vertices,
    const TArray<int32>& Indices, bool bClearExistingCollision)
{
    if (Mesh == nullptr)
    {
        return 0;
    }

    Mesh->Modify();
    if (Mesh->GetBodySetup() == nullptr)
    {
        Mesh->CreateBodySetup();
    }
    UBodySetup* Body = Mesh->GetBodySetup();
    if (Body == nullptr)
    {
        return 0;
    }

    Body->Modify();
    if (bClearExistingCollision)
    {
        Body->AggGeom.EmptyElements();
    }

    const int32 Added = AddConvexElement(Body, Vertices, Indices);
    if (Added == 0)
    {
        return 0;
    }

    Body->InvalidatePhysicsData();
    Body->bHasCookedCollisionData = false;
    Body->MarkPackageDirty();
    Mesh->PostEditChange();
    Mesh->MarkPackageDirty();
    return Added;
}

int32 UValorantPortingEditorLibrary::GetSimpleCollisionCount(UStaticMesh* Mesh)
{
    if (Mesh == nullptr || Mesh->GetBodySetup() == nullptr)
    {
        return 0;
    }
    return Mesh->GetBodySetup()->AggGeom.GetElementCount();
}

bool UValorantPortingEditorLibrary::SetUseComplexAsSimple(UStaticMesh* Mesh)
{
    if (Mesh == nullptr)
    {
        return false;
    }

    Mesh->Modify();
    if (Mesh->GetBodySetup() == nullptr)
    {
        Mesh->CreateBodySetup();
    }
    UBodySetup* Body = Mesh->GetBodySetup();
    if (Body == nullptr)
    {
        return false;
    }

    Body->Modify();
    Body->AggGeom.EmptyElements();
    Body->CollisionTraceFlag = CTF_UseComplexAsSimple;
    Body->InvalidatePhysicsData();
    Body->bHasCookedCollisionData = false;
    Body->MarkPackageDirty();
    Mesh->PostEditChange();
    Mesh->MarkPackageDirty();
    return true;
}

bool UValorantPortingEditorLibrary::IsUsingComplexAsSimple(UStaticMesh* Mesh)
{
    return Mesh != nullptr && Mesh->GetBodySetup() != nullptr &&
           Mesh->GetBodySetup()->CollisionTraceFlag == CTF_UseComplexAsSimple;
}

AActor* UValorantPortingEditorLibrary::CreateInstancedMeshActor(UWorld* World, UStaticMesh* Mesh,
    const TArray<FTransform>& WorldTransforms, const FString& Label, const FString& Folder, bool bVisible,
    bool bCastShadow)
{
    if (World == nullptr || Mesh == nullptr || WorldTransforms.Num() == 0)
    {
        return nullptr;
    }

    AActor* Actor = World->SpawnActor<AActor>(AActor::StaticClass(), FTransform::Identity);
    if (Actor == nullptr)
    {
        return nullptr;
    }

    USceneComponent* Root = NewObject<USceneComponent>(Actor, TEXT("Root"));
    if (Root == nullptr)
    {
        Actor->Destroy();
        return nullptr;
    }
    Actor->SetRootComponent(Root);
    Root->RegisterComponent();

    UInstancedStaticMeshComponent* Instances = NewObject<UInstancedStaticMeshComponent>(Actor);
    if (Instances == nullptr)
    {
        Actor->Destroy();
        return nullptr;
    }
    Instances->SetMobility(EComponentMobility::Static);
    Instances->SetStaticMesh(Mesh);
    Instances->SetCollisionProfileName(UCollisionProfile::BlockAll_ProfileName);
    Instances->SetCollisionEnabled(ECollisionEnabled::QueryAndPhysics);
    Instances->SetCanEverAffectNavigation(false);
    Instances->SetVisibility(bVisible);
    Instances->SetCastShadow(bCastShadow);

    // AddInstanceComponent is the key difference from the Python path: it registers the component as part of the
    // actor's serialized instance-component list, so a level save/reload keeps the ISM.
    Actor->AddInstanceComponent(Instances);
    Instances->RegisterComponent();
    Instances->AttachToComponent(Root, FAttachmentTransformRules::KeepRelativeTransform);
    for (const FTransform& Transform : WorldTransforms)
    {
        Instances->AddInstance(Transform, /*bWorldSpace=*/true);
    }

    Actor->SetActorLabel(Label);
    Actor->SetFolderPath(FName(*Folder));
    Instances->MarkPackageDirty();
    Actor->MarkPackageDirty();
    return Actor;
}

int32 UValorantPortingEditorLibrary::ApplyMontageSections(UAnimMontage* Montage, const TArray<FString>& Names,
    const TArray<FString>& NextSections, const TArray<float>& Times)
{
    if (Montage == nullptr)
    {
        return 0;
    }

    Montage->Modify();
    Montage->CompositeSections.Empty();
    const int32 Count = FMath::Min(FMath::Min(Names.Num(), NextSections.Num()), Times.Num());
    for (int32 Index = 0; Index < Count; ++Index)
    {
        FCompositeSection Section;
        Section.SectionName = FName(*Names[Index]);
        Section.NextSectionName = FName(*NextSections[Index]);
        Section.SetTime(Times[Index], EAnimLinkMethod::Absolute);
        Montage->CompositeSections.Add(Section);
    }
    Montage->PostEditChange();
    Montage->MarkPackageDirty();
    return Montage->CompositeSections.Num();
}

int32 UValorantPortingEditorLibrary::ApplyMontageSlots(UAnimMontage* Montage, const TArray<FString>& SlotNames)
{
    if (Montage == nullptr)
    {
        return 0;
    }

    Montage->Modify();
    for (int32 Index = 0; Index < SlotNames.Num(); ++Index)
    {
        const FName SlotName(*SlotNames[Index]);
        if (Montage->SlotAnimTracks.IsValidIndex(Index))
        {
            Montage->SlotAnimTracks[Index].SlotName = SlotName;
        }
        else
        {
            Montage->AddSlot(SlotName);
        }
    }
    Montage->PostEditChange();
    Montage->MarkPackageDirty();
    return Montage->SlotAnimTracks.Num();
}

IMPLEMENT_MODULE(FDefaultModuleImpl, ValorantPortingEditor);
