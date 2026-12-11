#include "ValorantPortingEditor.h"

#include "Engine/StaticMesh.h"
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

IMPLEMENT_MODULE(FDefaultModuleImpl, ValorantPortingEditor);
