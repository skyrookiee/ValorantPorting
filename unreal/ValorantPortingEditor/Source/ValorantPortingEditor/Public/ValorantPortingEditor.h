#pragma once

#include "CoreMinimal.h"
#include "Kismet/BlueprintFunctionLibrary.h"
#include "ValorantPortingEditor.generated.h"

class UStaticMesh;

/**
 * Editor-only bridge for data the UE 5.8 Python API cannot write: source simple-collision hulls.
 *
 * Python can import the mesh assets and save them, but StaticMesh/EditorStaticMeshLibrary expose no call that
 * adds a convex element from an arbitrary hull. These functions add the preserved FKConvexElem data directly to
 * the mesh BodySetup, so the native map can use the source collision instead of a box approximation.
 */
UCLASS()
class VALORANTPORTINGEDITOR_API UValorantPortingEditorLibrary : public UBlueprintFunctionLibrary
{
    GENERATED_BODY()

public:
    /** Copy the render geometry of HullMesh into Mesh's BodySetup as one convex element. */
    UFUNCTION(BlueprintCallable, Category = "ValorantPorting")
    static int32 ApplyCollisionFromHullMesh(UStaticMesh* Mesh, UStaticMesh* HullMesh, bool bClearExistingCollision);

    /** Add one convex element from raw local-space vertices and triangle indices. */
    UFUNCTION(BlueprintCallable, Category = "ValorantPorting")
    static int32 AddConvexCollision(UStaticMesh* Mesh, const TArray<FVector>& Vertices,
        const TArray<int32>& Indices, bool bClearExistingCollision);

    /** Number of simple-collision shapes currently on the mesh. */
    UFUNCTION(BlueprintCallable, Category = "ValorantPorting")
    static int32 GetSimpleCollisionCount(UStaticMesh* Mesh);
};
