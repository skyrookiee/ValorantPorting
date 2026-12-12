using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse_Conversion.Dto;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Engine;

namespace ValorantPorting.Export;

// Environmental animated props: a map's placed skeletal components with FSingleAnimationPlayData (a door, fan or
// switch playing an AnimSequence). The map tree stays per-level; this catalog does not flatten the map.
public sealed class MapAnimationCatalog
{
    public sealed class Prop
    {
        public string Map = "";
        public string Level = "";
        public string Actor = "";
        public string MeshPath = "";
        public string AnimationPath = "";
        public float PlayRate = 1;
    }

    public static List<Prop> Build(IFileProvider provider, MapCatalog.MapEntry map)
    {
        var props = new List<Prop>();
        try
        {
            var name = map.MapUrl[(map.MapUrl.LastIndexOf('/') + 1)..];
            if (provider.LoadPackageObject<UWorld>(map.MapUrl + "." + name) is not { } world) return props;
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Walk(UWorld levelWorld)
            {
                if (!visited.Add(levelWorld.GetPathName())) return;
                using var dto = new WorldDto(levelWorld);
                foreach (var actor in dto.Actors) WalkActor(actor, levelWorld.Name);
                foreach (var level in dto.StreamingLevels) Walk(level.World);
            }
            void WalkComponent(SceneComponentDto component, string level)
            {
                if (component is SkeletalMeshComponentDto skeletal &&
                    skeletal.AnimationData is { } animation &&
                    animation.AnimToPlay is { IsNull: false } animPtr)
                {
                    var mesh = skeletal.MeshPtr?.Load() as USkeletalMesh;
                    var anim = animPtr.Load();
                    if (mesh != null && anim != null)
                    {
                        props.Add(new Prop
                        {
                            Map = map.Name,
                            Level = level,
                            Actor = skeletal.Owner?.Name ?? "",
                            MeshPath = mesh.GetPathName(),
                            AnimationPath = anim.GetPathName(),
                            PlayRate = animation.SavedPlayRate,
                        });
                    }
                }
                foreach (var child in component.Children) WalkComponent(child, level);
                foreach (var actor in component.AttachedActors) WalkActor(actor, level);
            }
            void WalkActor(ActorDto actor, string level)
            {
                if (actor.RootComponent != null) WalkComponent(actor.RootComponent, level);
                foreach (var level2 in actor.StreamingLevels ?? []) Walk(level2.World);
            }
            Walk(world);
        }
        catch (Exception)
        {
            // A malformed map keeps its level tree; no invented animated props.
        }
        return props;
    }
}
