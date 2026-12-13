using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Wwise;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse_Conversion.Dto;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ValorantPorting;
using ValorantPorting.AppUtils;
using ValorantPorting.Export;
using ValorantPorting.Export.Blender;
using ValorantPorting.Services;
using ValorantPorting.Services.Endpoints;
using ValorantPorting.ViewModels;
using ValorantPorting.Views.Controls;

internal static class Program
{
    private static async Task<int> Main()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("pairnames"))
        {
            foreach (var action in new[] { "Equip", "Fire", "Reload" })
            {
                var fp = $"FP_Core_AK_S0_{action}";
                Console.WriteLine($"{fp} -> {AnimationPairs.GunClipName(fp) ?? "none"}");
            }
            Console.WriteLine($"FP_Core_AK_S0_IdlePose -> {AnimationPairs.GunClipName("FP_Core_AK_S0_IdlePose") ?? "none"}");
            Console.WriteLine($"TP_Core_AK_S0_Equip_UB -> {AnimationPairs.GunClipName("TP_Core_AK_S0_Equip_UB") ?? "none"}");
            var folder = "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims";
            var fpItem = new AnimationItem(folder + "/FP_Core_AK_S0_Reload", "FP_Core_AK_S0_Reload");
            var gunItem = new AnimationItem(folder + "/GN_Core_AK_S0_Reload", "GN_Core_AK_S0_Reload");
            var idleItem = new AnimationItem(folder + "/FP_Core_AK_S0_IdlePose", "FP_Core_AK_S0_IdlePose");
            var tpFolder = "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/3P/Anims";
            var tpItem = new AnimationItem(tpFolder + "/TP_Core_AK_S0_Reload", "TP_Core_AK_S0_Reload");
            var tpGunItem = new AnimationItem(tpFolder + "/GNTP_Core_AK_S0_Reload", "GNTP_Core_AK_S0_Reload");
            var tpEquip = new AnimationItem(tpFolder + "/TP_Core_AK_S0_Equip", "TP_Core_AK_S0_Equip");
            var skinFolder = "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims";
            var skinReload = new AnimationItem(skinFolder + "/FP_Core_AK_Afterglow_Reload_Montage", "FP_Core_AK_Afterglow_Reload_Montage");
            Console.WriteLine("Resolve FP_Core_AK_S0_Reload -> " + (AnimationPairs.GunClipFor(fpItem, new[] { gunItem })?.Name ?? "none"));
            Console.WriteLine("Resolve FP_Core_AK_S0_IdlePose -> " + (AnimationPairs.GunClipFor(idleItem, new[] { gunItem })?.Name ?? "none"));
            Console.WriteLine("Resolve TP_Core_AK_S0_Reload -> " + (AnimationPairs.GunClipFor(tpItem, new[] { tpGunItem })?.Name ?? "none"));
            Console.WriteLine("Resolve TP_Core_AK_S0_Equip -> " + (AnimationPairs.GunClipFor(tpEquip, new[] { tpGunItem })?.Name ?? "none"));
            Console.WriteLine("Resolve FP_Core_AK_Afterglow_Reload_Montage -> " + (AnimationPairs.GunClipFor(skinReload, new[] { gunItem })?.Name ?? "none"));
            return 0;
        }

        if (args.Contains("selftest"))
            return RunSelfTest();

        if (args.Contains("mappingprobe"))
        {
            var mappingsDir = Environment.GetEnvironmentVariable("VP_MAPPINGS_DIR")
                              ?? Path.Combine(AppContext.BaseDirectory, "Mappings");
            var pakRoot = Environment.GetEnvironmentVariable("VALORANT_PAKS")
                          ?? @"F:\Riot Games\VALORANT\live\ShooterGame\Content\Paks";
            var mapping = await GameMappings.ResolveMappingsAsync(mappingsDir, pakRoot);
            if (mapping is null)
            {
                Console.WriteLine("MAPPINGPROBE none dir=" + mappingsDir);
                return 1;
            }
            var types = new CUE4Parse.MappingsProvider.Usmap.FileUsmapTypeMappingsProvider(mapping)
                .MappingsForGame.Types.Count;
            var bytes = File.ReadAllBytes(mapping);
            var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
            Console.WriteLine($"MAPPINGPROBE path={mapping} version={GameMappings.LoadedVersion} " +
                              $"bytes={bytes.Length} types={types} sha256={sha}");
            return types > 0 ? 0 : 1;
        }

        if (args.Contains("manifestprobe"))
        {
            try
            {
                var api = new ApiEndpointViewModel();
                var manifest = api.ValorantApi.GetManifest(CancellationToken.None);
                Console.WriteLine("MANIFEST_PROBE chunks=" + manifest.Chunks.Length + " paks=" + manifest.Paks.Length);
                return manifest.Paks.Length > 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("MANIFEST_PROBE_FAIL " + ex);
                return 1;
            }
        }

        var outDir = Environment.GetEnvironmentVariable("VALORANT_PORTING_AUDIT_OUT")
                     ?? Path.Combine(Path.GetTempPath(), "opencode", "gold-export");
        Directory.CreateDirectory(outDir);
        Directory.SetCurrentDirectory(outDir);
        Directory.CreateDirectory(Path.Combine(outDir, "Assets"));

        var paks = Environment.GetEnvironmentVariable("VALORANT_PAKS")
                   ?? @"F:\Riot Games\VALORANT\live\ShooterGame\Content\Paks";
        AppSettings.Current = new AppSettings
        {
            ArchivePath = paks,
            InstallType = EInstallType.Local,
        };
        Console.WriteLine("PAKS " + AppSettings.Current.ArchivePath);

        var vm = new CUE4ParseViewModel(paks, EInstallType.Local);
        ApplicationService.AppVM.CUE4ParseVM = vm;
        await vm.Initialize();
        if (vm.Provider == null)
        {
            Console.WriteLine("NO_PROVIDER");
            return 2;
        }

        var mappingOverride = Environment.GetEnvironmentVariable("VALORANT_MAPPINGS");
        if (!string.IsNullOrWhiteSpace(mappingOverride) && File.Exists(mappingOverride))
        {
            vm.Provider.MappingsContainer = new FileUsmapTypeMappingsProvider(mappingOverride);
            Console.WriteLine("MAPPING_OVERRIDE " + mappingOverride);
        }

        if (args.Contains("soundprobe"))
        {
            var terms = args.SkipWhile(a => a != "soundprobe").Skip(1).ToList();
            var filter = terms.FirstOrDefault() ?? "Play_Wp_AK47";
            var entries = GameSounds.List(vm.Provider)
                .Where(e => e.EventName.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .Take(5).ToList();
            if (entries.Count == 0)
            {
                Console.WriteLine("SOUNDPROBE_NONE " + filter);
                return 1;
            }
            foreach (var entry in entries)
            {
                var name = entry.EventPath[(entry.EventPath.LastIndexOf('/') + 1)..];
                var audio = vm.Provider.LoadPackageObject<UAkAudioEvent>($"{entry.EventPath}.{name}");
                Console.WriteLine($"SOUNDPROBE_EVENT {entry.EventPath} radius={audio.MaxAttenuationRadius} " +
                                  $"min={audio.MinimumDuration} max={audio.MaximumDuration} infinite={audio.IsInfinite}");
            }
            var first = entries[0];
            var variants = GameSounds.Variants(vm.Provider, first.EventPath);
            Console.WriteLine("SOUNDPROBE_VARIANTS " + variants.Count);
            if (variants.Count > 0 && GameSounds.Wav(first.EventPath, variants[0]) is { } wav)
                Console.WriteLine("SOUNDPROBE_WAV " + wav);
            return 0;
        }

        if (args.Contains("soundprepare"))
        {
            var objectPath = args.SkipWhile(a => a != "soundprepare").Skip(1).FirstOrDefault();
            if (objectPath is null) { Console.WriteLine("SOUNDPREPARE needs an object path"); return 1; }
            var package = objectPath[..objectPath.LastIndexOf('.')].Replace("/Game/", "ShooterGame/Content/");
            var item = new AnimationItem(package, objectPath[(objectPath.LastIndexOf('.') + 1)..]);
            var index = AbilityResolver.Shared(vm.Provider);
            var sources = AnimationSounds.SourcesOf(item);
            foreach (var source in sources)
                Console.WriteLine($"SOUNDPREPARE_SOURCE {source} cues={AnimationSounds.Read(vm.Provider, source).Count}");
            var placed = AnimationSounds.Prepare(vm.Provider, sources,
                AnimationSounds.IsFirstPerson(item), new AnimationSounds.Links(index.FilesUsing, index.FilesUsedBy));
            Console.WriteLine("SOUNDPREPARE_COUNT " + placed.Count);
            foreach (var sound in placed)
                Console.WriteLine($"SOUNDPREPARE {sound.Name} time={sound.Time:0.####} radius={sound.MaxAttenuationRadius} " +
                                  $"duration={sound.Duration:0.####} infinite={sound.Infinite} loop={sound.Loop} " +
                                  $"voice={sound.Voice} path={sound.Path}");
            return 0;
        }

        if (args.Contains("worldprobe"))
        {
            var terms = args.SkipWhile(a => a != "worldprobe").Skip(1).ToList();
            var mapUrl = terms.FirstOrDefault() ?? "/Game/Maps/Ascent/Ascent";
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Report(CUE4Parse.UE4.Objects.Engine.UWorld world, string label)
            {
                if (!visited.Add(world.GetPathName()))
                {
                    Console.WriteLine("WORLDPROBE_SKIP cycle " + label);
                    return;
                }
                using var dto = new WorldDto(world);
                int staticMeshes = 0, instancedComponents = 0, instances = 0, skeletal = 0, lights = 0, landscapes = 0, shapes = 0, other = 0;
                void Walk(SceneComponentDto? component)
                {
                    if (component is null) return;
                    switch (component)
                    {
                        case InstancedStaticMeshComponentDto instanced:
                            instancedComponents++;
                            instances += instanced.Transforms.Length;
                            break;
                        case StaticMeshComponentDto:
                            staticMeshes++;
                            break;
                        case SkeletalMeshComponentDto:
                            skeletal++;
                            break;
                        case LandscapeMeshComponentDto:
                            landscapes++;
                            break;
                        case LightComponentBaseDto:
                            lights++;
                            break;
                        case ShapeComponentDto:
                            shapes++;
                            break;
                        case MeshComponentDto:
                            other++;
                            break;
                    }
                    foreach (var child in component.Children) Walk(child);
                    foreach (var actor in component.AttachedActors) Walk(actor.RootComponent);
                }
                foreach (var actor in dto.Actors) Walk(actor.RootComponent);
                Console.WriteLine("WORLDPROBE " + label + " path=" + world.GetPathName() +
                                  " actors=" + dto.Actors.Count + " sublevels=" + dto.StreamingLevels.Count +
                                  " static=" + staticMeshes + " instancedComponents=" + instancedComponents +
                                  " instances=" + instances + " skeletal=" + skeletal + " lights=" + lights +
                                  " landscapes=" + landscapes + " shapes=" + shapes + " otherMesh=" + other);
                foreach (var level in dto.StreamingLevels) Report(level.World, level.World.Name);
            }
            var world = await vm.Provider.LoadPackageObjectAsync<CUE4Parse.UE4.Objects.Engine.UWorld>(mapUrl);
            if (world is null)
            {
                Console.WriteLine("WORLDPROBE_MISSING " + mapUrl);
                return 1;
            }
            Report(world, world.Name);
            return 0;
        }

        if (args.Contains("vfxcatalog"))
        {
            var metadata = MetadataIndex.LoadOrBuild(vm.Provider, Path.Combine(outDir, "metadata-index.json"),
                MapExport.LastGameUpdate());
            var items = VfxCatalog.List(metadata.Index.Particles);
            Console.WriteLine($"VFXCATALOG total={items.Count} fromCache={metadata.FromCache} " +
                              $"particleAssets={metadata.Index.Particles.Count} " +
                              $"finisher={items.Count(item => item.Category == "Finisher")} " +
                              $"ability={items.Count(item => item.Category == "Ability")} " +
                              $"weapon={items.Count(item => item.Category == "Weapon")} " +
                              $"map={items.Count(item => item.Category == "Map")} " +
                              $"other={items.Count(item => item.Category == "Other")}");
            foreach (var item in items.Take(12))
                Console.WriteLine($"VFX {item.Category}|{item.Name}|{item.Path}");
            return items.Count > 0 ? 0 : 1;
        }

        if (args.Contains("audiorelations"))
        {
            var item = new AnimationItem(
                "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/Anims/FP_Core_AK_Hellfire_Reload_Montage",
                "FP_Core_AK_Hellfire_Reload_Montage");
            var sources = AnimationSounds.SourcesOf(item);
            var cues = new List<string>();
            foreach (var source in sources)
                cues.AddRange(AnimationSounds.Read(vm.Provider, source).Select(sound => source + "|" + sound.EventPath));
            Console.WriteLine($"AUDIORELATIONS clip={item.Name} sources={sources.Count} cues={cues.Count}");
            foreach (var cue in cues.Take(20)) Console.WriteLine("AUDIOCUE " + cue);
            return cues.Count > 0 ? 0 : 1;
        }

        if (args.Contains("materialinspect"))
        {
            var skinPath = args.SkipWhile(a => a != "materialinspect").Skip(1).FirstOrDefault()
                ?? "/Game/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset.AK_Hellfire_PrimaryAsset_C";
            var chromaPath = "/Game/Equippables/Guns/Rifles/AK/Hellfire/Chromas/v1/AK_Hellfire_v1_PrimaryAsset.AK_Hellfire_v1_PrimaryAsset_C";
            var skin = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(skinPath)?.ClassDefaultObject.Load();
            var chroma = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(chromaPath);
            if (skin == null) { Console.WriteLine("MATERIALINSPECT_NONE"); return 1; }
            var materials = MaterialInspector.Build(skin, chroma, null);
            Console.WriteLine($"MATERIALINSPECT materials={materials.Count} " +
                              $"textures={materials.Sum(item => item.Textures.Count)} " +
                              $"scalars={materials.Sum(item => item.Scalars.Count)} " +
                              $"vectors={materials.Sum(item => item.Vectors.Count)} " +
                              $"switches={materials.Sum(item => item.Switches.Count)}");
            Console.WriteLine(MaterialInspector.Describe(materials));
            return materials.Count > 0 ? 0 : 1;
        }

        if (args.Contains("fidelityscene"))
        {
            var fidelityBase = Path.Combine(outDir, "animset-Wushu_AK_Hellfire_AnimSet-scene.json");
            if (!File.Exists(fidelityBase)) { Console.WriteLine("FIDELITYSCENE_NO_BASE " + fidelityBase); return 1; }
            var root = JObject.Parse(File.ReadAllText(fidelityBase));
            var steps = new JArray();
            var original = (JArray)root["Data"]!["Steps"]!;
            steps.Add(original[0].DeepClone());
            steps.Add(original[1].DeepClone());
            var clips = new[]
            {
                ("FP_Core_AK_S0_Reload", "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_Reload"),
                ("FP_Core_Melee_AfterGlow2_Attack1_Montage", "ShooterGame/Content/Equippables/Melee/Afterglow2/Anims/FP_Core_Melee_AfterGlow2_Attack1_Montage"),
                ("FP_Core_Rifle_Idle_Additive", "ShooterGame/Content/Characters/_Core/1P/Anims/Rifle/FP_Core_Rifle_Idle_Additive"),
            };
            foreach (var (name, package) in clips)
            {
                var item = new AnimationItem(package, name);
                var psa = await AnimationExport.ExportPsa(item);
                if (psa == null) { Console.WriteLine("FIDELITYSCENE_NO_PSA " + name); return 2; }
                var metadata = await AnimationMetadata.FromItemsAsync(new[] { item });
                var animMessage = BlenderService.AnimationMessage(name, psa, sceneTarget: "agent:FP", mode: "Replace",
                    metadata: metadata);
                steps.Add(JObject.FromObject(animMessage));
            }
            root["Data"]!["Steps"] = steps;
            root["Data"]!["Name"] = "FID-02 Animation Scene";
            var scenePath = Path.Combine(outDir, "fid02-scene.json");
            File.WriteAllText(scenePath, root.ToString(Formatting.Indented));
            Console.WriteLine($"FIDELITYSCENE wrote={scenePath} steps={steps.Count} clips={clips.Length}");
            return 0;
        }

        if (args.Contains("fidelityanim"))
        {
            var clips = new[]
            {
                ("Wushu charselect montage", "ShooterGame/Content/Characters/Wushu/S0/CharSelect/Anims/CS_Wushu_S0_CharSelect_Montage", "CS_Wushu_S0_CharSelect_Montage"),
                ("AK FP reload", "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_Reload", "FP_Core_AK_S0_Reload"),
                ("Melee attack montage", "ShooterGame/Content/Equippables/Melee/Afterglow2/Anims/FP_Core_Melee_AfterGlow2_Attack1_Montage", "FP_Core_Melee_AfterGlow2_Attack1_Montage"),
                ("FP rifle additive", "ShooterGame/Content/Characters/_Core/1P/Anims/Rifle/FP_Core_Rifle_Idle_Additive", "FP_Core_Rifle_Idle_Additive"),
            };
            foreach (var (label, package, name) in clips)
            {
                var item = new AnimationItem(package, name);
                var metadata = await AnimationMetadata.FromItemsAsync(new[] { item });
                foreach (var source in metadata)
                {
                    var segments = source.Slots.Sum(slot => slot.Segments.Count);
                    Console.WriteLine($"FIDELITYANIM {label} type={source.Type} length={source.SequenceLength:0.####} " +
                                      $"frames={source.NumFrames} rate={source.RateScale:0.####} additive={source.AdditiveAnimType} " +
                                      $"root={source.RootMotion} notifies={source.Notifies.Count} sections={source.Sections.Count} " +
                                      $"slots={source.Slots.Count} segments={segments}");
                }
            }
            return 0;
        }

        if (args.Contains("mapvalidation"))
        {
            var terms = args.SkipWhile(a => a != "mapvalidation").Skip(1).ToList();
            var mapUrl = terms.FirstOrDefault() ?? "/Game/Maps/Ascent/Ascent";
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int levels = 0, actors = 0, staticMeshes = 0, instancedComponents = 0, instances = 0, skeletal = 0,
                lights = 0, landscapes = 0, shapes = 0, other = 0;
            void WalkWorld(CUE4Parse.UE4.Objects.Engine.UWorld world)
            {
                if (!visited.Add(world.GetPathName())) return;
                levels++;
                using var dto = new WorldDto(world);
                actors += dto.Actors.Count;
                void Walk(SceneComponentDto? component)
                {
                    if (component is null) return;
                    switch (component)
                    {
                        case InstancedStaticMeshComponentDto instanced:
                            instancedComponents++;
                            instances += instanced.Transforms.Length;
                            break;
                        case StaticMeshComponentDto: staticMeshes++; break;
                        case SkeletalMeshComponentDto: skeletal++; break;
                        case LandscapeMeshComponentDto: landscapes++; break;
                        case LightComponentBaseDto: lights++; break;
                        case ShapeComponentDto: shapes++; break;
                        case MeshComponentDto: other++; break;
                    }
                    foreach (var child in component.Children) Walk(child);
                    foreach (var actor in component.AttachedActors) Walk(actor.RootComponent);
                }
                foreach (var actor in dto.Actors) Walk(actor.RootComponent);
                foreach (var level in dto.StreamingLevels) WalkWorld(level.World);
            }
            var world = await vm.Provider.LoadPackageObjectAsync<CUE4Parse.UE4.Objects.Engine.UWorld>(mapUrl);
            if (world is null) { Console.WriteLine("MAPVALIDATION_MISSING " + mapUrl); return 1; }
            WalkWorld(world);
            Console.WriteLine($"MAPVALIDATION map={world.Name} levels={levels} actors={actors} static={staticMeshes} " +
                              $"instancedComponents={instancedComponents} instances={instances} skeletal={skeletal} " +
                              $"lights={lights} landscapes={landscapes} shapes={shapes} otherMesh={other}");
            return 0;
        }

        if (args.Contains("fidelity"))
        {
            var terms = args.SkipWhile(a => a != "fidelity").Skip(1).ToList();
            var manifestPath = terms.FirstOrDefault();
            if (manifestPath is null || !File.Exists(manifestPath))
            {
                Console.WriteLine("FIDELITY needs an existing manifest.json");
                return 1;
            }
            var text = File.ReadAllText(manifestPath);
            var manifest = JsonConvert.DeserializeObject<ExportManifest>(text);
            if (manifest is null)
            {
                Console.WriteLine("FIDELITY could not parse " + manifestPath);
                return 1;
            }
            var reportPath = Path.Combine(Path.GetDirectoryName(manifestPath)!,
                ExportManifest.SafeName(manifest.Name) + ".fidelity.md");
            File.WriteAllText(reportPath, manifest.BuildReport());
            Console.WriteLine("FIDELITY " + reportPath);
            return 0;
        }

        if (args.Contains("mapnative"))
        {
            var terms = args.SkipWhile(a => a != "mapnative").Skip(1).ToList();
            if (terms.Count < 2) { Console.WriteLine("MAPNATIVE needs <name> <mapUrl> [maxActors] [levelFilter]"); return 1; }
            var maxActors = terms.Count > 2 && int.TryParse(terms[2], out var limit) ? limit : 0;
            var levelFilter = terms.Count > 3 ? terms[3] : null;
            var map = new MapItem(terms[0], terms[1], null);
            var manifest = ValorantPorting.Export.Unreal.UnrealMapExport.ExportNative(map, maxActors, levelFilter)
                .GetAwaiter().GetResult();
            Console.WriteLine("MAPNATIVE " + (manifest ?? "FAILED"));
            return manifest is null ? 1 : 0;
        }

        if (args.Contains("mapprobe"))
        {
            var terms = args.SkipWhile(a => a != "mapprobe").Skip(1).ToList();
            if (terms.Count < 2) { Console.WriteLine("MAPPROBE needs <name> <mapUrl>"); return 1; }
            var map = new MapItem(terms[0], terms[1], null);
            var manifest = MapExport.ExportUnreal(map).GetAwaiter().GetResult();
            Console.WriteLine("MAPPROBE " + (manifest ?? "FAILED"));
            return manifest is null ? 1 : 0;
        }

        if (args.Contains("tejoagent"))
        {
            var primary = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(
                "ShooterGame/Content/Characters/Cashew/Cashew_PrimaryAsset.Cashew_PrimaryAsset_C");
            var dataAsset = primary?.ClassDefaultObject.Load();
            var characterClass = dataAsset?.GetOrDefault<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>("Character");
            var main = characterClass?.ClassDefaultObject.Load();
            if (main == null)
            {
                Console.WriteLine("TEJO_MISSING");
                return 2;
            }

            var tejoData = await ExportData.Create(main, EAssetType.Character, null,
                new ExportChoices(0, ECharacterModels.All), dataAsset);
            tejoData.Name = "Tejo";
            var tejoSettings = new BlenderExportSettings
            {
                ReorientBones = true,
                FirstPersonCamera = true,
                SceneRole = "agent",
                AnimationFilterKey = "character|Characters/Cashew/|Tejo"
            };
            var tejoMessage = BlenderService.ExportMessage(tejoData, tejoSettings);
            var tejoPath = Path.Combine(@"C:\Users\WH04M1\AppData\Local\Temp\opencode\tejo-vandal-default", "tejo-agent.json");
            Directory.CreateDirectory(Path.GetDirectoryName(tejoPath));
            await File.WriteAllTextAsync(tejoPath, JsonConvert.SerializeObject(tejoMessage));
            Console.WriteLine("TEJO_AGENT " + tejoPath);
            foreach (var part in tejoData.Parts)
                Console.WriteLine("TEJO_PART " + part.MeshName + " disabled=[" + string.Join(",", part.DisabledSections) + "]");
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("defaultvandal"))
        {
            var primary = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(
                "ShooterGame/Content/Equippables/Guns/Rifles/AK/Standard/AssaultRifle_AK_Standard_PrimaryAsset.AssaultRifle_AK_Standard_PrimaryAsset_C");
            var main = primary?.ClassDefaultObject.Load();
            if (main == null)
            {
                Console.WriteLine("DEFAULT_VANDAL_MISSING");
                return 2;
            }

            var vandalData = await ExportData.Create(main, EAssetType.Weapon, null,
                new ExportChoices(4, ECharacterModels.All), main);
            vandalData.Name = "Default Vandal";
            var vandalScene = Newtonsoft.Json.Linq.JObject.Parse(
                await File.ReadAllTextAsync(@"C:\Users\WH04M1\AppData\Local\Temp\opencode\tejo-fixture\scene.json"));
            var vandalSteps = (Newtonsoft.Json.Linq.JArray) vandalScene["Data"]!["Steps"]!;
            var agentStep = (Newtonsoft.Json.Linq.JObject) vandalSteps[0];
            var gunStep = (Newtonsoft.Json.Linq.JObject) vandalSteps[1];
            agentStep["Settings"]!["FirstPersonCamera"] = true;
            gunStep["Data"] = Newtonsoft.Json.Linq.JToken.FromObject(vandalData);
            gunStep["AssetsRoot"] = outDir + @"\Assets";
            gunStep["Settings"] = Newtonsoft.Json.Linq.JToken.FromObject(new BlenderExportSettings
            {
                ReorientBones = false,
                SceneRole = "gun",
                SceneTarget = "agent:FP",
                AnimationFilterKey = "weapon|Equippables/Guns/Rifles/AK/|Default Vandal"
            });
            var scenePath = Path.Combine(@"C:\Users\WH04M1\AppData\Local\Temp\opencode\tejo-vandal-default", "scene.json");
            Directory.CreateDirectory(Path.GetDirectoryName(scenePath));
            await File.WriteAllTextAsync(scenePath, vandalScene.ToString(Newtonsoft.Json.Formatting.Indented));
            Console.WriteLine("DEFAULT_VANDAL_SCENE " + scenePath);
            foreach (var part in vandalData.Parts)
                Console.WriteLine("DEFAULT_VANDAL_PART " + part.MeshPath + " -> " + part.MeshName);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("search"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "search").Skip(1).ToList();
            foreach (var file in vm.Provider.Files.Keys
                         .Where(f => terms.Count == 0 || terms.Any(t => f.Contains(t, StringComparison.OrdinalIgnoreCase)))
                         .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                Console.WriteLine("FILE " + file);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("gltfprobe"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "gltfprobe").Skip(1).ToList();
            var scenePath = terms.FirstOrDefault() ?? Path.Combine(outDir, "matrix", "Agent30_Wushu_fp.json");
            var wantedType = terms.Skip(1).FirstOrDefault() ?? "Character";
            var scene = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(scenePath));
            var step = scene["Data"]!["Steps"]!.First(s => s["Data"]?["Type"]?.ToString() == wantedType);
            var exportData = step["Data"]!.ToObject<ValorantPorting.Export.ExportData>();
            var result = await ValorantPorting.Export.Unreal.UnrealGltfExport.Export(exportData, scenePath);
            Console.WriteLine("GLTFPROBE folder=" + result.Folder + " meshes=" + result.Meshes.Count +
                              " textures=" + result.Textures.Count + " failures=" + result.Failures.Count);
            foreach (var mesh in result.Meshes) Console.WriteLine("GLTFPROBE_MESH " + mesh);
            foreach (var failure in result.Failures) Console.WriteLine("GLTFPROBE_FAIL " + failure);
            return result.Failures.Count == 0 && result.Meshes.Count > 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("sceneprobe"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "sceneprobe").Skip(1).ToList();
            var scenePath = terms.FirstOrDefault() ?? Path.Combine(outDir, "matrix", "Agent30_Wushu_fp.json");
            var scene = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(scenePath));
            var steps = scene["Data"]!["Steps"]!.ToList();
            var pieces = new List<ValorantPorting.Export.Unreal.UnrealSceneExport.Piece>();
            foreach (var step in steps.Where(s => s["Data"]?["Type"]?.ToString() != "Animation"))
            {
                var exportData = step["Data"]!.ToObject<ValorantPorting.Export.ExportData>()!;
                var stepSettings = step["Settings"]!.ToObject<ValorantPorting.Export.Blender.BlenderExportSettings>()!;
                pieces.Add(new ValorantPorting.Export.Unreal.UnrealSceneExport.Piece(exportData, stepSettings));
            }
            var sceneName = scene["Data"]!["Name"]!.ToString();
            var result = await ValorantPorting.Export.Unreal.UnrealSceneExport.Export(sceneName, pieces,
                steps.Cast<object>().ToList());
            Console.WriteLine("SCENEPROBE folder=" + result.Folder + " gltf=" + result.Gltf.Count +
                              " fbx=" + result.Fbx.Count + " animations=" + result.Animations.Count +
                              " failures=" + result.Failures.Count + " manifest=" + result.Manifest);
            foreach (var failure in result.Failures) Console.WriteLine("SCENEPROBE_FAIL " + failure);
            foreach (var animation in result.Animations) Console.WriteLine("SCENEPROBE_ANIM " + animation);
            return result.Gltf.Count > 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("dumpanim"))
        {
            var objectPath = Environment.GetCommandLineArgs().SkipWhile(a => a != "dumpanim").Skip(1).FirstOrDefault();
            if (objectPath is null) { Console.WriteLine("DUMPANIM needs an object path"); return 1; }
            var anim = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.Animation.UAnimationAsset>(objectPath);
            Console.WriteLine("DUMPANIM " + objectPath + " :: " + anim.GetType().FullName);
            foreach (var field in anim.GetType().GetFields(System.Reflection.BindingFlags.Public |
                                                           System.Reflection.BindingFlags.NonPublic |
                                                           System.Reflection.BindingFlags.Instance))
            {
                object? value = null;
                try { value = field.GetValue(anim); } catch { }
                var text = value switch
                {
                    null => "null",
                    System.Collections.IEnumerable items and not string => "[" + string.Join(", ",
                        items.Cast<object?>().Take(8).Select(i => i?.ToString() ?? "null")) + "]",
                    _ => value.ToString(),
                };
                Console.WriteLine($"  FIELD {field.Name} ({field.FieldType.Name}) = {text}");
            }
            foreach (var property in anim.GetType().GetProperties(System.Reflection.BindingFlags.Public |
                                                                  System.Reflection.BindingFlags.NonPublic |
                                                                  System.Reflection.BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length > 0) continue;
                object? value = null;
                try { value = property.GetValue(anim); } catch { }
                var text = value switch
                {
                    null => "null",
                    System.Collections.IEnumerable items and not string => "[" + string.Join(", ",
                        items.Cast<object?>().Take(8).Select(i => i?.ToString() ?? "null")) + "]",
                    _ => value.ToString(),
                };
                Console.WriteLine($"  PROPERTY {property.Name} ({property.PropertyType.Name}) = {text}");
            }
            if (anim is CUE4Parse.UE4.Assets.Exports.Animation.UAnimMontage montage)
            {
                void Dump(string label, object? value, int depth)
                {
                    var indent = new string(' ', depth * 2);
                    if (value is null) { Console.WriteLine($"{indent}{label} = null"); return; }
                    if (value is string || value.GetType().IsPrimitive || value.GetType().IsEnum)
                    { Console.WriteLine($"{indent}{label} = {value}"); return; }
                    if (value is System.Collections.IEnumerable items)
                    {
                        var index = 0;
                        foreach (var item in items) { Dump($"{label}[{index++}]", item, depth + 1); if (index > 50) break; }
                        return;
                    }
                    Console.WriteLine($"{indent}{label} ({value.GetType().Name})");
                    if (depth >= 6) return;
                    foreach (var field in value.GetType().GetFields(System.Reflection.BindingFlags.Public |
                                                                  System.Reflection.BindingFlags.NonPublic |
                                                                  System.Reflection.BindingFlags.Instance))
                    {
                        object? fieldValue = null;
                        try { fieldValue = field.GetValue(value); } catch { }
                        if (fieldValue is not null && fieldValue.GetType().Name.Contains("ResolvedObject"))
                        {
                            Console.WriteLine($"{new string(' ', (depth + 1) * 2)}{field.Name} = {fieldValue}");
                            continue;
                        }
                        Dump(field.Name, fieldValue, depth + 1);
                    }
                }
                Dump("Notifies", montage.Notifies, 0);
                Dump("CompositeSections", montage.CompositeSections, 0);
                Dump("SlotAnimTracks", montage.SlotAnimTracks, 0);
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("animmetadata"))
        {
            var objectPath = Environment.GetCommandLineArgs().SkipWhile(a => a != "animmetadata").Skip(1).FirstOrDefault();
            if (objectPath is null) { Console.WriteLine("ANIMMETADATA needs an object path"); return 1; }
            var package = objectPath[..objectPath.LastIndexOf('.')].Replace("/Game/", "ShooterGame/Content/");
            var item = new AnimationItem(package, objectPath[(objectPath.LastIndexOf('.') + 1)..]);
            var metadata = await AnimationMetadata.FromItemsAsync(new[] { item });
            foreach (var source in metadata)
            {
                Console.WriteLine($"ANIMMETADATA {source.Name} type={source.Type} length={source.SequenceLength:0.####} " +
                                  $"frames={source.NumFrames} rate={source.RateScale} loop={source.Loop} root={source.RootMotion} " +
                                  $"rootLock={source.RootMotionRootLock} additive={source.AdditiveAnimType} " +
                                  $"notifies={source.Notifies.Count} sections={source.Sections.Count} slots={source.Slots.Count} " +
                                  $"curves={source.Curves.Count}");
                foreach (var notify in source.Notifies)
                    Console.WriteLine($"  NOTIFY {notify.Name} class={notify.Class} time={notify.Time:0.####} " +
                                      $"duration={notify.Duration:0.####} track={notify.TrackIndex} tick={notify.TickType}");
                foreach (var section in source.Sections)
                    Console.WriteLine($"  SECTION {section.Name} next={section.NextSection} time={section.Time:0.####} link={section.LinkMethod}");
                foreach (var slot in source.Slots)
                {
                    Console.WriteLine($"  SLOT {slot.Name} segments={slot.Segments.Count}");
                    foreach (var segment in slot.Segments)
                        Console.WriteLine($"    SEGMENT {segment.Animation} start={segment.StartPos:0.####} " +
                                          $"anim={segment.AnimStartTime:0.####}-{segment.AnimEndTime:0.####} rate={segment.PlayRate} loops={segment.LoopingCount}");
                }
                foreach (var curve in source.Curves)
                    Console.WriteLine($"  CURVE {curve.Name} keys={curve.Keys.Count}");
            }
            return metadata.Count > 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("blendmanifest"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "blendmanifest").Skip(1).ToList();
            var scenePath = terms.FirstOrDefault() ?? Path.Combine(outDir, "matrix", "Agent30_Wushu_fp.json");
            var scene = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(scenePath));
            var steps = scene["Data"]!["Steps"]!.ToList();
            var models = new List<ValorantPorting.Export.ExportData>();
            foreach (var step in steps.Where(s => s["Data"]?["Type"]?.ToString() != "Animation"))
                models.Add(step["Data"]!.ToObject<ValorantPorting.Export.ExportData>()!);
            var sceneName = scene["Data"]!["Name"]!.ToString();
            var manifest = SceneManifest.Build(sceneName, "blender", models, steps.Cast<object>().ToList(), sceneName);
            manifest.Files["psa"] = SceneManifest.PsaFiles(manifest.AnimationSteps);
            var folder = Path.Combine(outDir, "Exports", "Blender", ExportManifest.SafeName(sceneName));
            Directory.CreateDirectory(folder);
            var writtenScene = Path.Combine(folder, "scene.json");
            File.WriteAllText(writtenScene, BlenderService.SceneMessageJson(sceneName, steps.Cast<object>().ToList()));
            manifest.Files["scene"] = new List<string> { writtenScene };
            manifest.Write(folder);
            Console.WriteLine($"BLENDMANIFEST folder={folder} steps={manifest.AnimationSteps.Count} " +
                              $"sources={manifest.AnimationSources.Count} psas={manifest.Files["psa"].Count} " +
                              $"notifies={manifest.AnimationSources.Sum(s => s.Notifies.Count)} " +
                              $"sections={manifest.AnimationSources.Sum(s => s.Sections.Count)} " +
                              $"manifest={manifest.Files["manifest"][0]}");
            return manifest.AnimationSteps.Count > 0 && manifest.Files["psa"].Count > 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("dumpmesh"))
        {
            var objectPath = Environment.GetCommandLineArgs().SkipWhile(a => a != "dumpmesh").Skip(1).FirstOrDefault();
            if (objectPath is null) { Console.WriteLine("DUMPMESH needs an object path"); return 1; }
            var mesh = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMesh>(objectPath);
            Console.WriteLine($"DUMPMESH {objectPath} LODModels={mesh.LODModels?.Length ?? 0} LODInfo={mesh.LODInfo?.Length ?? 0} " +
                              $"MeshSockets={mesh.Sockets?.Length ?? 0} Skeleton={mesh.Skeleton?.ResolvedObject?.GetPathName() ?? ""}");
            for (var i = 0; i < (mesh.LODModels?.Length ?? 0); i++)
            {
                var lod = mesh.LODModels![i];
                Console.WriteLine($"  LOD{i} sections={lod.Sections?.Length ?? 0} vertices={lod.NumVertices} " +
                                  $"indices={lod.Indices?.Buffer?.Length ?? 0} texcoords={lod.NumTexCoords} skip={lod.SkipLod}");
            }
            if (mesh.Skeleton?.Load() is CUE4Parse.UE4.Assets.Exports.Animation.USkeleton skeleton)
            {
                Console.WriteLine($"  SKELETON {skeleton.GetPathName()} sockets={skeleton.Sockets.Length} bones={skeleton.BoneCount}");
                foreach (var index in skeleton.Sockets)
                {
                    if (index.IsNull || index.Load() is not CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMeshSocket socket) continue;
                    Console.WriteLine($"    SOCKET {socket.SocketName.Text} bone={socket.BoneName.Text} " +
                                      $"loc={socket.RelativeLocation} rot={socket.RelativeRotation} scale={socket.RelativeScale}");
                }
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("meshsockets"))
        {
            var objectPath = Environment.GetCommandLineArgs().SkipWhile(a => a != "meshsockets").Skip(1).FirstOrDefault();
            if (objectPath is null) { Console.WriteLine("MESHSOCKETS needs an object path"); return 1; }
            var mesh = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMesh>(objectPath);
            var parts = new List<ValorantPorting.Export.ExportPart>();
            ValorantPorting.Export.ExportHelpers.Mesh(mesh, parts);
            await Task.WhenAll(ValorantPorting.Export.ExportHelpers.Tasks);
            var manifest = ValorantPorting.Export.ExportManifest.From(
                new ValorantPorting.Export.ExportData { Name = mesh.Name, Type = "Character", Parts = parts }, "test");
            foreach (var part in manifest.Parts)
            {
                Console.WriteLine($"MESHLOD {part.MeshName} lod={part.LodIndex}/{part.LodCount} sockets={part.Sockets.Count}");
                foreach (var socket in part.Sockets)
                    Console.WriteLine($"MESHSOCKET {part.MeshName} {socket.Name} bone={socket.Bone} " +
                                      $"loc=({socket.LocationX},{socket.LocationY},{socket.LocationZ}) " +
                                      $"rot=({socket.RotationPitch},{socket.RotationYaw},{socket.RotationRoll})");
            }
            return manifest.Parts.Count > 0 && manifest.Parts.Sum(p => p.Sockets.Count) > 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("collisionflags"))
        {
            var manifestPath = Environment.GetCommandLineArgs().SkipWhile(a => a != "collisionflags").Skip(1).FirstOrDefault();
            if (manifestPath is null || !File.Exists(manifestPath))
            {
                Console.WriteLine("COLLISIONFLAGS needs an existing manifest.json");
                return 1;
            }
            var manifest = JsonConvert.DeserializeObject<ExportManifest>(File.ReadAllText(manifestPath));
            if (manifest is null)
            {
                Console.WriteLine("COLLISIONFLAGS could not parse " + manifestPath);
                return 1;
            }
            int simple = 0, complex = 0, none = 0;
            foreach (var part in manifest.Parts)
            {
                part.ComplexCollision = false;
                if (part.Collision.Count > 0)
                {
                    simple++;
                    continue;
                }
                if (string.IsNullOrWhiteSpace(part.SourceMeshPath))
                {
                    none++;
                    continue;
                }
                try
                {
                    var mesh = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.StaticMesh.UStaticMesh>(part.SourceMeshPath);
                    if (mesh is not null && !mesh.BodySetup.IsNull &&
                        mesh.BodySetup.TryLoad<CUE4Parse.UE4.Objects.PhysicsEngine.UBodySetup>(out var body) &&
                        body.CookedFormatData is { Formats.Count: > 0 })
                    {
                        part.ComplexCollision = true;
                        complex++;
                    }
                    else
                    {
                        none++;
                    }
                }
                catch (Exception)
                {
                    none++;
                }
            }
            File.WriteAllText(manifestPath, JsonConvert.SerializeObject(manifest, Formatting.Indented));
            var reportPath = Path.Combine(Path.GetDirectoryName(manifestPath)!,
                ExportManifest.SafeName(manifest.Name) + ".fidelity.md");
            File.WriteAllText(reportPath, manifest.BuildReport());
            Console.WriteLine($"COLLISIONFLAGS simple={simple} complex={complex} none={none} report={reportPath}");
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("collisionprobe"))
        {
            var objectPath = Environment.GetCommandLineArgs().SkipWhile(a => a != "collisionprobe").Skip(1).FirstOrDefault();
            if (objectPath is null) { Console.WriteLine("COLLISIONPROBE needs a static mesh path or a manifest.json"); return 1; }
            if (objectPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                var manifest = JsonConvert.DeserializeObject<ExportManifest>(File.ReadAllText(objectPath));
                if (manifest is null) { Console.WriteLine("COLLISIONPROBE could not parse " + objectPath); return 1; }
                var paths = manifest.Parts.Select(part => part.SourceMeshPath)
                    .Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                int loaded = 0, aggMeshes = 0, boxes = 0, spheres = 0, capsules = 0, convexMeshes = 0, convexElems = 0, convexVerts = 0;
                int complexMeshes = 0;
                long complexBytes = 0;
                var complexKeys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var examples = new List<string>();
                foreach (var meshPath in paths)
                {
                    CUE4Parse.UE4.Assets.Exports.StaticMesh.UStaticMesh? sourceMesh = null;
                    try { sourceMesh = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.StaticMesh.UStaticMesh>(meshPath); }
                    catch (Exception e) { Console.WriteLine("COLLISIONPROBE_LOAD_FAIL " + meshPath + " " + e.Message); }
                    if (sourceMesh is null) continue;
                    loaded++;
                    if (!sourceMesh.BodySetup.TryLoad<CUE4Parse.UE4.Objects.PhysicsEngine.UBodySetup>(out var setup)) continue;
                    if (setup.CookedFormatData is { Formats.Count: > 0 } formats)
                    {
                        complexMeshes++;
                        foreach (var format in formats.Formats)
                        {
                            var key = format.Key.ToString();
                            complexKeys[key] = complexKeys.GetValueOrDefault(key) + 1;
                            complexBytes += format.Value.Header.SizeOnDisk;
                        }
                    }
                    if (setup.AggGeom is not { } geom) continue;
                    var count = geom.BoxElems.Length + geom.SphereElems.Length + geom.SphylElems.Length +
                                geom.ConvexElems.Length + geom.TaperedCapsuleElems.Length;
                    if (count == 0) continue;
                    aggMeshes++;
                    boxes += geom.BoxElems.Length;
                    spheres += geom.SphereElems.Length;
                    capsules += geom.SphylElems.Length;
                    convexMeshes += geom.ConvexElems.Length > 0 ? 1 : 0;
                    convexElems += geom.ConvexElems.Length;
                    convexVerts += geom.ConvexElems.Sum(elem => elem.VertexData.Length);
                    if (examples.Count < 12)
                        examples.Add($"{sourceMesh.Name}: boxes={geom.BoxElems.Length} spheres={geom.SphereElems.Length} " +
                                     $"capsules={geom.SphylElems.Length} convex={geom.ConvexElems.Length} " +
                                     $"verts={geom.ConvexElems.Sum(elem => elem.VertexData.Length)}");
                }
                Console.WriteLine($"COLLISIONPROBE_MANIFEST meshes={paths.Count} loaded={loaded} withAgg={aggMeshes} " +
                                  $"boxes={boxes} spheres={spheres} capsules={capsules} convexMeshes={convexMeshes} " +
                                  $"convexElems={convexElems} convexVerts={convexVerts} complexMeshes={complexMeshes} " +
                                  $"complexBytes={complexBytes} complexFormats={string.Join(",", complexKeys.Select(pair => pair.Key + ":" + pair.Value))}");
                foreach (var example in examples) Console.WriteLine("COLLISIONPROBE_EXAMPLE " + example);
                return 0;
            }
            var mesh = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.StaticMesh.UStaticMesh>(objectPath);
            if (mesh is null) { Console.WriteLine("COLLISIONPROBE_MISSING " + objectPath); return 1; }
            Console.WriteLine("COLLISIONPROBE " + objectPath + " bodyNull=" + mesh.BodySetup.IsNull);
            if (mesh.BodySetup.TryLoad<CUE4Parse.UE4.Objects.PhysicsEngine.UBodySetup>(out var body) &&
                body.AggGeom is { } agg)
            {
                Console.WriteLine($"COLLISIONPROBE_COUNTS boxes={agg.BoxElems.Length} spheres={agg.SphereElems.Length} " +
                                  $"capsules={agg.SphylElems.Length} convex={agg.ConvexElems.Length} tapered={agg.TaperedCapsuleElems.Length}");
                foreach (var box in agg.BoxElems.Take(5))
                    Console.WriteLine($"COLLISIONPROBE_BOX center=({box.Center.X},{box.Center.Y},{box.Center.Z}) " +
                                      $"size=({box.X},{box.Y},{box.Z}) rot=({box.Rotation.Pitch},{box.Rotation.Yaw},{box.Rotation.Roll})");
                foreach (var sphere in agg.SphereElems.Take(5))
                    Console.WriteLine($"COLLISIONPROBE_SPHERE center=({sphere.Center.X},{sphere.Center.Y},{sphere.Center.Z}) radius={sphere.Radius}");
                foreach (var capsule in agg.SphylElems.Take(5))
                    Console.WriteLine($"COLLISIONPROBE_CAPSULE center=({capsule.Center.X},{capsule.Center.Y},{capsule.Center.Z}) " +
                                      $"radius={capsule.Radius} length={capsule.Length}");
                foreach (var convex in agg.ConvexElems.Take(5))
                    Console.WriteLine($"COLLISIONPROBE_CONVEX vertices={convex.VertexData.Length} indices={convex.IndexData.Length} " +
                                      $"box=({convex.ElemBox.Min.X},{convex.ElemBox.Min.Y},{convex.ElemBox.Min.Z})-({convex.ElemBox.Max.X},{convex.ElemBox.Max.Y},{convex.ElemBox.Max.Z}) " +
                                      $"t=({convex.Transform.Translation.X},{convex.Transform.Translation.Y},{convex.Transform.Translation.Z}) " +
                                      $"s=({convex.Transform.Scale3D.X},{convex.Transform.Scale3D.Y},{convex.Transform.Scale3D.Z}) " +
                                      $"q=({convex.Transform.Rotation.X},{convex.Transform.Rotation.Y},{convex.Transform.Rotation.Z},{convex.Transform.Rotation.W})");
            }
            else
            {
                Console.WriteLine("COLLISIONPROBE_NO_AGG");
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("socketprobe"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "socketprobe").Skip(1).ToList();
            var objectPath = terms.FirstOrDefault() ??
                             "/Game/Characters/Wushu/S0/3P/Models/TP_Wushu_S0_Skelmesh.TP_Wushu_S0_Skelmesh";
            var mesh = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMesh>(objectPath);
            var parts = new List<ValorantPorting.Export.ExportPart>();
            ValorantPorting.Export.ExportHelpers.Mesh(mesh, parts);
            await Task.WhenAll(ValorantPorting.Export.ExportHelpers.Tasks);
            var exportData = new ValorantPorting.Export.ExportData { Name = "TP Wushu Sockets", Type = "Character", Parts = parts };
            var result = await ValorantPorting.Export.Unreal.UnrealGltfExport.Export(exportData, objectPath);
            var manifest = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(result.Manifest));
            var sockets = manifest["Parts"]?.SelectMany(p => p["Sockets"] ?? new Newtonsoft.Json.Linq.JArray()).ToList() ??
                          new List<Newtonsoft.Json.Linq.JToken>();
            Console.WriteLine($"SOCKETPROBE gltf={result.Meshes.Count} failures={result.Failures.Count} " +
                              $"sockets={sockets.Count} manifest={result.Manifest}");
            foreach (var socket in sockets)
                Console.WriteLine($"SOCKETPROBE_SOCKET {socket["Name"]} bone={socket["Bone"]} " +
                                  $"rot=({socket["RotationPitch"]},{socket["RotationYaw"]},{socket["RotationRoll"]})");
            return sockets.Count > 0 && result.Failures.Count == 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("lodprobe"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "lodprobe").Skip(1).ToList();
            var objectPath = terms.FirstOrDefault() ??
                             "/Game/Characters/Wushu/S0/3P/Models/TP_Wushu_S0_Skelmesh.TP_Wushu_S0_Skelmesh";
            var mesh = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMesh>(objectPath);
            var parts = new List<ValorantPorting.Export.ExportPart>();
            ValorantPorting.Export.ExportHelpers.Mesh(mesh, parts);
            await Task.WhenAll(ValorantPorting.Export.ExportHelpers.Tasks);
            var lodMessage = new
            {
                AssetsRoot = Directory.GetCurrentDirectory().Replace("\\", "/") + "/Assets",
                Data = new { Name = "TP Wushu LODs", Type = "Character", Parts = parts },
                Settings = new { ReorientBones = true }
            };
            var folder = Path.Combine(outDir, "matrix");
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, "TP_Wushu_LODs.json");
            File.WriteAllText(file, JsonConvert.SerializeObject(lodMessage, Formatting.Indented));
            Console.WriteLine($"LODPROBE {file} parts={parts.Count} " +
                              string.Join(",", parts.Select(p => p.LodIndex + "/" + p.LodCount)));
            return parts.Count >= 2 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("listexports"))
        {
            var packages = Environment.GetCommandLineArgs().SkipWhile(a => a != "listexports").Skip(1).ToList();
            foreach (var package in packages)
            {
                Console.WriteLine("LISTEXPORTS " + package);
                foreach (var export in vm.Provider.LoadPackageObjects(package))
                    Console.WriteLine("  " + export.Name + " :: " + export.ExportType);
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("dumpasset"))
        {
            var objectPaths = Environment.GetCommandLineArgs().SkipWhile(a => a != "dumpasset").Skip(1).ToList();
            foreach (var objectPath in objectPaths)
            {
                Console.WriteLine("DUMPASSET " + objectPath);
                var obj = vm.Provider.LoadPackageObject(objectPath);
                if (obj is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass cls)
                    obj = cls.ClassDefaultObject.Load();
                if (obj == null) { Console.WriteLine("  NULL"); continue; }
                Console.WriteLine("  OBJECT " + obj.Name + " :: " + obj.ExportType);
                foreach (var property in obj.Properties)
                {
                    var value = property.Tag?.GenericValue;
                    var text = value switch
                    {
                        CUE4Parse.UE4.Objects.UObject.FPackageIndex index => index.Name ?? "null",
                        CUE4Parse.UE4.Objects.UObject.FName name => name.Text,
                        CUE4Parse.UE4.Objects.UObject.FSoftObjectPath softPath => softPath.AssetPathName.Text,
                        null => "null",
                        _ => value.ToString() ?? "null",
                    };
                    Console.WriteLine("  PROP " + property.Name.Text + " = " + text +
                                      " [CLR " + (value?.GetType().FullName ?? "null") + "]");
                    if (value is CUE4Parse.UE4.Assets.Objects.UScriptMap map)
                    {
                        foreach (var (mapKey, mapValue) in map.Properties)
                        {
                            var keyText = mapKey.GenericValue switch
                            {
                                CUE4Parse.UE4.Objects.UObject.FName name => name.Text,
                                CUE4Parse.UE4.Objects.UObject.FPackageIndex index => index.Name ?? "null",
                                CUE4Parse.UE4.Assets.Objects.FStructFallback fallback =>
                                    string.Join(",", fallback.Properties.Select(p => p.Name.Text + "=" + p.Tag?.GenericValue)),
                                _ => mapKey.GenericValue?.ToString() ?? mapKey.ToString()
                            };
                            var valueText = mapValue?.GenericValue switch
                            {
                                CUE4Parse.UE4.Objects.UObject.FSoftObjectPath softPath => softPath.AssetPathName.Text,
                                CUE4Parse.UE4.Objects.UObject.FPackageIndex index =>
                                    index.Name + " :: " + (index.Load()?.ExportType ?? "unloaded"),
                                CUE4Parse.UE4.Assets.Objects.FStructFallback fallback =>
                                    string.Join(",", fallback.Properties.Select(p => p.Name.Text + "=" + p.Tag?.GenericValue)),
                                null => "null",
                                var other => other.ToString() ?? "null"
                            };
                            Console.WriteLine("    MAP " + keyText + " -> " + valueText);
                        }
                    }
                    else if (value is System.Collections.IEnumerable items and not string)
                    {
                        var itemIndex = 0;
                        foreach (var item in items)
                        {
                            Console.WriteLine("    ITEM " + itemIndex++ + " " +
                                              (item is UObject objItem ? objItem.Name + " :: " + objItem.ExportType : item?.ToString() ?? "null"));
                        }
                    }
                    else if (value is CUE4Parse.UE4.Assets.Objects.UScriptArray scriptArray)
                    {
                        var itemIndex = 0;
                        foreach (var item in scriptArray.Properties)
                        {
                            var itemValue = item?.GenericValue;
                            Console.WriteLine("    ITEM " + itemIndex++ + " " +
                                              (itemValue is UObject objItem ? objItem.Name + " :: " + objItem.ExportType :
                                               itemValue is CUE4Parse.UE4.Objects.UObject.FPackageIndex index
                                                   ? index.Name + " :: " + (index.Load()?.ExportType ?? "unloaded")
                                                   :
                                               itemValue?.ToString() ?? "null"));
                        }
                    }
                }
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("dumpweapon"))
        {
            void Describe(UObject? obj, string indent)
            {
                if (obj == null) return;
                Console.WriteLine(indent + "OBJECT " + obj.Name + " :: " + obj.ExportType);
                foreach (var property in obj.Properties)
                {
                    var value = property.Tag?.GenericValue;
                    var text = value switch
                    {
                        CUE4Parse.UE4.Objects.UObject.FPackageIndex index => index.Name ?? "null",
                        CUE4Parse.UE4.Objects.UObject.FName name => name.Text,
                        CUE4Parse.UE4.Objects.UObject.FSoftObjectPath softPath => softPath.AssetPathName.Text,
                        null => "null",
                        _ => value.ToString() ?? "null"
                    };
                    Console.WriteLine(indent + "  PROP " + property.Name.Text + " = " + text);
                    if (value is CUE4Parse.UE4.Assets.Objects.UScriptMap map)
                    {
                        foreach (var (key, mapValue) in map.Properties)
                        {
                            var keyText = key.GenericValue switch
                            {
                                CUE4Parse.UE4.Objects.UObject.FName name => name.Text,
                                CUE4Parse.UE4.Assets.Objects.FStructFallback fallback =>
                                    string.Join(",", fallback.Properties.Select(p => p.Name.Text + "=" + p.Tag?.GenericValue)),
                                _ => key.GenericValue?.ToString() ?? key.ToString()
                            };
                            var valueText = mapValue?.GenericValue switch
                            {
                                CUE4Parse.UE4.Objects.UObject.FSoftObjectPath softPath => softPath.AssetPathName.Text,
                                CUE4Parse.UE4.Objects.UObject.FPackageIndex index => index.Name ?? "null",
                                CUE4Parse.UE4.Assets.Objects.FStructFallback fallback =>
                                    string.Join(",", fallback.Properties.Select(p => p.Name.Text + "=" + p.Tag?.GenericValue)),
                                null => "null",
                                var other => other.ToString() ?? "null"
                            };
                            Console.WriteLine(indent + "    MAP " + keyText + " -> " + valueText);
                        }
                    }
                }
            }

            foreach (var package in new[]
                     {
                         "ShooterGame/Content/Equippables/Guns/Rifles/AK/AssaultRifle_AK",
                         "ShooterGame/Content/Equippables/Guns/Rifles/AK/AKPrimaryAsset",
                     })
            {
                Console.WriteLine("PACKAGE " + package);
                foreach (var export in vm.Provider.LoadPackageObjects(package))
                {
                    Console.WriteLine("  EXPORT " + export.Name + " :: " + export.ExportType);
                    if (export is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass generated)
                        Describe(generated.ClassDefaultObject.Load(), "    ");
                    else
                        Describe(export, "    ");
                }
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("dumpskel"))
        {
            foreach (var package in new[]
                     {
                         "ShooterGame/Content/Characters/_Core/3P/Models/Core_Skeleton",
                         "ShooterGame/Content/Characters/_Core/1P/Models/FP_Core_Skeleton",
                         "ShooterGame/Content/Characters/Cashew/S0/3P/Models/TP_Cashew_S0_Skelmesh",
                         "ShooterGame/Content/Characters/Cashew/S0/3P/Models/TP_Cashew_S0_Skelmesh_Skeleton",
                         "ShooterGame/Content/Characters/Cashew/S0/1P/Models/FP_Cashew_S0_Skelmesh",
                         "ShooterGame/Content/Characters/Cashew/S0/1P/Models/FP_Cashew_S0_Skelmesh_Skeleton",
                         "ShooterGame/Content/Equippables/Guns/_Core/Models/GN_Core_Skeleton",
                         "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/Models/GN_AK_S0_Skelmesh",
                         "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/Models/GN_AK_Hellfire_Skelmesh",
                     })
            {
                Console.WriteLine("PACKAGE " + package);
                var exports = vm.Provider.LoadPackageObjects(package);
                foreach (var export in exports)
                {
                    Console.WriteLine("  EXPORT " + export.Name + " :: " + export.ExportType);
                    if (export is CUE4Parse.UE4.Assets.Exports.Animation.USkeleton skeleton)
                    {
                        Console.WriteLine("    BONECOUNT " + skeleton.BoneCount);
                        var refs = skeleton.ReferenceSkeleton;
                        for (var i = 0; i < refs.FinalRefBoneInfo.Length; i++)
                        {
                            var info = refs.FinalRefBoneInfo[i];
                            if (!new[] { "Root", "MasterWeapon", "MasterWeaponAim", "WeaponGameOverride", "R_WeaponPoint",
                                    "L_WeaponPoint", "R_Weapon_HandTarget", "L_Weapon_HandTarget", "R_Hand", "L_Hand",
                                    "Camera" }.Contains(info.Name.Text)) continue;
                            var pose = refs.FinalRefBonePose[i];
                            Console.WriteLine($"    REF {i} {info.Name.Text} parent={info.ParentIndex} " +
                                              $"t={pose.Translation} r={pose.Rotation} s={pose.Scale3D}");
                        }
                        foreach (var socket in skeleton.Sockets.Select(s => s?.Load()).OfType<CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMeshSocket>())
                            Console.WriteLine($"    SKELSOCKET {socket.SocketName.Text} bone={socket.BoneName.Text} " +
                                              $"loc={socket.RelativeLocation} rot={socket.RelativeRotation} scale={socket.RelativeScale}");
                    }
                    if (export is CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMesh mesh)
                    {
                        Console.WriteLine("    SKELETON " + (mesh.Skeleton?.Name ?? "null") +
                                          " refbones=" + (mesh.ReferenceSkeleton?.FinalRefBoneInfo.Length ?? -1));
                        foreach (var socket in mesh.Sockets.Select(s => s?.Load()).OfType<CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMeshSocket>())
                            Console.WriteLine($"    MESHSOCKET {socket.SocketName.Text} bone={socket.BoneName.Text} " +
                                              $"loc={socket.RelativeLocation} rot={socket.RelativeRotation} scale={socket.RelativeScale}");
                    }
                }
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("matrix"))
            return await MatrixExport.Run(vm);

        if (Environment.GetCommandLineArgs().Contains("families"))
            return await MatrixExport.RunFamilies(vm);

        if (Environment.GetCommandLineArgs().Contains("agents"))
            return await MatrixExport.RunAgents(vm);

        if (Environment.GetCommandLineArgs().Contains("special"))
            return await MatrixExport.RunSpecial(vm);

        if (Environment.GetCommandLineArgs().Contains("additivecheck"))
        {
            var checks = new[]
            {
                ("ShooterGame/Content/Characters/_Core/3P/Anims/TP_Core_Idle_UB", "TP_Core_Idle_UB"),
                ("ShooterGame/Content/Characters/_Core/1P/Anims/Rifle/FP_Core_Rifle_Idle_Additive", "FP_Core_Rifle_Idle_Additive"),
            };
            foreach (var (package, name) in checks)
            {
                var item = new ValorantPorting.Views.Controls.AnimationItem(package, name);
                var additive = await ValorantPorting.Export.AnimationExport.AdditiveBase(item);
                Console.WriteLine("ADDITIVE " + name + " -> " + (additive is null
                    ? "null"
                    : $"{additive.Type} base={additive.BasePath ?? "rest"} fraction={additive.BaseFraction:F4} scaled={additive.BaseScaled}"));
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("sequencecheck"))
        {
            static string Normalize(string path) => path.Replace("/Game/", "ShooterGame/Content/");
            var candidates = new[]
            {
                "ShooterGame/Content/Characters/Phoenix/S0/CharSelect/Anims/CS_Phoenix_S0_CharSelect_Montage",
                "ShooterGame/Content/Characters/Wushu/S0/CharSelect/Anims/CS_Wushu_S0_CharSelect_Montage",
                "ShooterGame/Content/Characters/Sprinter/S0/CharSelect/Anims/CS_Sprinter_S0_CharSelect_Intro_Montage",
            };
            foreach (var package in candidates)
            {
                var name = package[(package.LastIndexOf('/') + 1)..];
                var montageItem = new ValorantPorting.Views.Controls.AnimationItem(package, name);
                var items = new List<ValorantPorting.Views.Controls.AnimationItem> { montageItem };
                try
                {
                    var montage = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.Animation.UAnimMontage>(package + "." + name);
                    if (montage == null) { Console.WriteLine("SEQUENCE_MISSING " + package); continue; }
                    foreach (var clipPath in montage.SlotAnimTracks.SelectMany(t => t.AnimTrack?.AnimSegments ?? [])
                                 .Select(s => s.AnimReference?.ResolvedObject?.GetPathName()).Where(p => p != null))
                    {
                        var normalized = Normalize(clipPath!);
                        var dot = normalized.LastIndexOf('.');
                        if (dot <= 0) continue;
                        var clipPackage = normalized[..dot];
                        var clipName = normalized[(dot + 1)..];
                        items.Add(new ValorantPorting.Views.Controls.AnimationItem(clipPackage, clipName));
                    }
                    var classified = ValorantPorting.Export.AnimationMontages.Classify(vm.Provider, items);
                    var sequence = classified.Sequences.TryGetValue(montageItem, out var clips);
                    Console.WriteLine("SEQUENCE " + name + " montageClips=" + (clips?.Count ?? 0) +
                                      " sequence=" + sequence + " hidden=" + classified.Hidden.Contains(montageItem));
                    if (sequence)
                    {
                        foreach (var clip in clips!)
                            Console.WriteLine("  SEQUENCE_CLIP " + clip.Name);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("SEQUENCE_ERROR " + name + " " + ex.Message);
                }
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("filtercheck"))
        {
            static AnimationItem Item(string package, string name) => new("ShooterGame/Content/" + package, name);
            var cases = new (string Key, AnimationItem Item, bool Expected, string Label)[]
            {
                ("agent|Characters/Clay/|Raze|FP", Item("Characters/_Core/1P/Anims/Rifle/FP_Rifle_Idle", "FP_Rifle_Idle"), true, "shared FP core clip without _Core_ in its name"),
                ("agent|Characters/Clay/|Raze|FP", Item("Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_WalkAdd", "FP_Core_AK_S0_WalkAdd"), true, "weapon shared FP walk"),
                ("agent|Characters/Clay/|Raze|FP", Item("Characters/Clay/S0/Ability_4/1P/Anims/FP_Clay_S0_4_Walk", "FP_Clay_S0_4_Walk"), true, "agent's own walk"),
                ("agent|Characters/Clay/|Raze|FP", Item("Characters/Wushu/S0/1P/Anims/FP_Wushu_S0_4_Walk", "FP_Wushu_S0_4_Walk"), false, "another agent's FP walk"),
                ("agent|Characters/Clay/|Raze|TP", Item("Characters/_Core/3P/Anims/TP_Core_CrouchWalkE_LB", "TP_Core_CrouchWalkE_LB"), true, "shared TP crouch walk"),
                ("agent|Characters/Clay/|Raze|TP", Item("Characters/_Core/3P/Anims/Rifle/Core_Rifle_Idle", "Core_Rifle_Idle"), true, "older core 3P idle without TP_ prefix"),
                ("agent|Characters/Clay/|Raze|TP", Item("Characters/_Core/3P/Anims/Rifle/Rifle_Fire", "Rifle_Fire"), true, "older core 3P fire without TP_ prefix"),
                ("agent|Characters/Clay/|Raze|TP", Item("Characters/Wushu/S0/3P/Anims/TP_Wushu_S0_4_Walk_LB", "TP_Wushu_S0_4_Walk_LB"), false, "another agent's TP walk"),
                ("agent|Characters/Clay/|Raze|CS", Item("Characters/Clay/S0/CharSelect/Anims/CS_Clay_S0_CharSelect_Idle", "CS_Clay_S0_CharSelect_Idle"), true, "own character-select idle"),
                ("agent|Characters/Clay/|Raze|CS", Item("Characters/Wushu/S0/CharSelect/Anims/CS_Wushu_S0_Idle_Loop", "CS_Wushu_S0_Idle_Loop"), false, "another agent's character-select idle"),
                ("weapon|Equippables/Guns/Rifles/AK/|Vandal", Item("Equippables/Guns/Rifles/AK/S0/1P/Anims/GN_Core_AK_S0_Reload", "GN_Core_AK_S0_Reload"), true, "Vandal's own 1P gun reload"),
                ("weapon|Equippables/Guns/Rifles/AK/|Vandal", Item("Equippables/Guns/Rifles/AK/S0/3P/Anims/GNTP_Core_AK_S0_Reload", "GNTP_Core_AK_S0_Reload"), true, "Vandal's own 3P gun reload"),
                ("weapon|Equippables/Guns/Rifles/AK/|Vandal", Item("Equippables/Guns/Rifles/Carbine/S0/1P/Anims/GN_Core_Carbine_S0_Reload", "GN_Core_Carbine_S0_Reload"), false, "another gun's 1P reload"),
                ("weapon|Equippables/Guns/Rifles/AK/|Vandal", Item("Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_Reload", "FP_Core_AK_S0_Reload"), false, "the agent's arm reload is not a gun clip"),
            };
            var failed = 0;
            foreach (var c in cases)
            {
                var filter = ValorantPorting.Views.Controls.AnimationFilterOption.Parse(c.Key);
                if (filter is null) { Console.WriteLine("FILTER_FAIL parse " + c.Key); failed++; continue; }
                var actual = ValorantPorting.ViewModels.MainViewModel.AnimationMatchesFilter(c.Item, filter.Value);
                var ok = actual == c.Expected;
                if (!ok) failed++;
                Console.WriteLine("FILTER " + (ok ? "PASS" : "FAIL") + " " + c.Label + " expected=" + c.Expected + " actual=" + actual + " key=" + c.Key);
            }
            Console.WriteLine("FILTER_TOTAL cases=" + cases.Length + " failed=" + failed);
            return failed == 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("charvisibility"))
        {
            var listPath = Path.Combine(outDir, "char-anim-files.txt");
            var typePath = Path.Combine(outDir, "char-anims.tsv");
            if (!File.Exists(listPath) || !File.Exists(typePath)) { Console.WriteLine("CHARVIS missing inputs"); return 2; }
            var files = File.ReadAllLines(listPath);
            var types = File.ReadAllLines(typePath);
            if (files.Length != types.Length) { Console.WriteLine("CHARVIS line mismatch " + files.Length + " vs " + types.Length); return 2; }

            var registry = vm.AssetDataBuffers.Where(a => a is not null).ToList();
            var items = ValorantPorting.Export.AnimationCatalog.WithFullBodyPairs(
                ValorantPorting.Export.AnimationCatalog.Build(vm.Provider, registry));
            var classified = ValorantPorting.Export.AnimationMontages.Classify(vm.Provider, items);
            var byPath = items.GroupBy(i => i.ObjectPath, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var visible = items.Where(i => !classified.Hidden.Contains(i)).Select(i => i.ObjectPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var missingSequences = new List<string>();
            var hiddenMontages = 0;
            var visibleSequences = 0;
            var nonAnimations = 0;
            var counts = new Dictionary<string, (int Visible, int Hidden, int NonAnimation)>();
            for (var i = 0; i < files.Length; i++)
            {
                var package = files[i][..^".uasset".Length];
                var name = package[(package.LastIndexOf('/') + 1)..];
                var objectPath = package + "." + name;
                var type = types[i].Split('|')[1];
                var category = name.Contains("CrouchWalk", StringComparison.OrdinalIgnoreCase) ? "CrouchWalk" :
                    name.Contains("CrouchIdle", StringComparison.OrdinalIgnoreCase) ? "CrouchIdle" :
                    name.Contains("CrouchIn", StringComparison.OrdinalIgnoreCase) ? "CrouchIn" :
                    name.Contains("CrouchOut", StringComparison.OrdinalIgnoreCase) ? "CrouchOut" :
                    name.Contains("JumpLand", StringComparison.OrdinalIgnoreCase) ? "JumpLand" :
                    name.Contains("Jump", StringComparison.OrdinalIgnoreCase) ? "Jump" :
                    name.Contains("Walk", StringComparison.OrdinalIgnoreCase) ? "Walk" :
                    name.Contains("Run", StringComparison.OrdinalIgnoreCase) ? "Run" :
                    name.Contains("Turn", StringComparison.OrdinalIgnoreCase) ? "Turn" :
                    name.Contains("Idle", StringComparison.OrdinalIgnoreCase) ? "Idle" : "Other";
                var bucket = counts.GetValueOrDefault(category);
                if (type == "AnimSequence")
                {
                    if (visible.Contains(objectPath)) { visibleSequences++; bucket.Visible++; }
                    else { missingSequences.Add(objectPath); bucket.Hidden++; }
                }
                else if (type == "AnimMontage")
                {
                    if (visible.Contains(objectPath)) { visibleSequences++; bucket.Visible++; }
                    else { hiddenMontages++; bucket.Hidden++; }
                }
                else
                {
                    nonAnimations++; bucket.NonAnimation++;
                }
                counts[category] = bucket;
            }
            foreach (var (category, c) in counts.OrderByDescending(c => c.Value.Visible + c.Value.Hidden + c.Value.NonAnimation))
                Console.WriteLine("CHARVIS_CATEGORY " + category + " visible=" + c.Visible + " hidden=" + c.Hidden + " nonAnimation=" + c.NonAnimation);
            Console.WriteLine("CHARVIS_TOTAL files=" + files.Length + " visibleSequences=" + visibleSequences +
                              " hiddenMontages=" + hiddenMontages + " nonAnimations=" + nonAnimations +
                              " missingSequences=" + missingSequences.Count);
            foreach (var missing in missingSequences.Take(20)) Console.WriteLine("CHARVIS_MISSING " + missing);
            return missingSequences.Count == 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("exportpsa"))
        {
            var names = Environment.GetCommandLineArgs().SkipWhile(a => a != "exportpsa").Skip(1).ToList();
            foreach (var name in names)
            {
                if (ValorantPorting.Export.AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers)
                        .FirstOrDefault(i => i.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is not { } item)
                { Console.WriteLine("EXPORTPSA_MISSING " + name); continue; }
                var psa = await ValorantPorting.Export.AnimationExport.ExportPsa(item);
                Console.WriteLine("EXPORTPSA " + name + " -> " + (psa ?? "null"));
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("additiveaudit"))
        {
            var listPath = Path.Combine(outDir, "char-anim-files.txt");
            if (!File.Exists(listPath)) { Console.WriteLine("ADDITIVEAUDIT missing " + listPath); return 2; }
            int total = 0, additive = 0, valid = 0, invalid = 0, empty = 0;
            var bad = new List<string>();
            foreach (var file in File.ReadAllLines(listPath))
            {
                total++;
                var package = file[..^".uasset".Length];
                try
                {
                    if (!vm.Provider.TryLoadPackageObject(package, out UObject asset)) continue;
                    if (asset is not CUE4Parse.UE4.Assets.Exports.Animation.UAnimSequence sequence) continue;
                    if (sequence.NumFrames <= 0) { empty++; continue; }
                    if (sequence.AdditiveAnimType == CUE4Parse.UE4.Assets.Exports.Animation.EAdditiveAnimationType.AAT_None) continue;
                    additive++;
                    if (sequence.IsValidAdditive()) valid++;
                    else { invalid++; bad.Add(package); }
                }
                catch (Exception ex) { invalid++; bad.Add(package + "|" + ex.Message); }
            }
            Console.WriteLine("ADDITIVEAUDIT total_files=" + total + " additive=" + additive + " valid=" + valid +
                              " invalid=" + invalid + " empty_frames=" + empty);
            foreach (var row in bad.Take(30)) Console.WriteLine("ADDITIVEAUDIT_BAD " + row);
            File.WriteAllLines(Path.Combine(outDir, "additive-invalid.txt"), bad);
            return invalid == 0 && empty == 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("texprobe"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "texprobe").Skip(1).ToList();
            var texturePath = terms.FirstOrDefault() ??
                              "ShooterGame/Content/Characters/Wushu/S0/3P/Materials/TP_Wushu_S0_DF.TP_Wushu_S0_DF";
            var texture = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.Texture.UTexture2D>(texturePath);
            if (texture is null)
            {
                Console.WriteLine("TEXPROBE_MISSING " + texturePath);
                return 1;
            }
            var folder = Path.Combine(outDir, "texprobe");
            Directory.CreateDirectory(folder);
            var top = Path.Combine(folder, texture.Name + ".png");
            var written = ExportHelpers.SaveTextureMips(texture, top);
            Console.WriteLine("TEXPROBE " + texturePath + " mips=" + (texture.PlatformData?.Mips?.Length ?? 0) +
                              " first=" + texture.GetFirstMipIndex() + " files=" + written.Count);
            foreach (var file in written)
                Console.WriteLine("TEXPROBE_MIP " + Path.GetFileName(file) + " " + new FileInfo(file).Length);
            return written.Count > 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("matdump"))
        {
            var materialPath = Environment.GetCommandLineArgs().SkipWhile(a => a != "matdump").Skip(1).FirstOrDefault();
            if (materialPath is null) { Console.WriteLine("MATDUMP needs an object path"); return 1; }
            var material = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.Material.UMaterialInstanceConstant>(materialPath);
            var (textures, scalars, vectors, switches) = ExportHelpers.MaterialParameters(material);
            Console.WriteLine("MATDUMP " + materialPath + " textures=" + textures.Count + " scalars=" + scalars.Count +
                              " vectors=" + vectors.Count + " switches=" + switches.Count);
            foreach (var item in switches) Console.WriteLine("  MATDUMP_SWITCH " + item.Name + " = " + item.Value);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("matprobe"))
        {
            var materialPath = Environment.GetCommandLineArgs().SkipWhile(a => a != "matprobe").Skip(1).FirstOrDefault();
            if (materialPath is null) { Console.WriteLine("MATPROBE needs an object path"); return 1; }
            var material = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.Material.UMaterialInterface>(materialPath);
            Console.WriteLine("MATPROBE " + materialPath + " :: " + material?.ExportType);
            if (material is CUE4Parse.UE4.Assets.Exports.Material.UMaterialInstance instance)
            {
                foreach (var parameter in instance.StaticParameters?.StaticSwitchParameters ?? [])
                    Console.WriteLine("  SWITCH " + parameter.Name + " = " + parameter.Value + " override=" + parameter.bOverride);
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("exportpsaraw"))
        {
            var name = Environment.GetCommandLineArgs().SkipWhile(a => a != "exportpsaraw").Skip(1).FirstOrDefault();
            if (name is null) { Console.WriteLine("EXPORTPSARAW needs a name"); return 1; }
            var item = ValorantPorting.Export.AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers)
                .FirstOrDefault(i => i.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (item is null) { Console.WriteLine("EXPORTPSARAW_MISSING " + name); return 2; }
            var animation = await vm.Provider.LoadPackageObjectAsync<CUE4Parse.UE4.Assets.Exports.Animation.UAnimationAsset>(item.ObjectPath);
            var session = new CUE4Parse_Conversion.ExportSession { MaxDegreeOfParallelism = 1 };
            session.Add(new CUE4Parse_Conversion.Exporters.AnimationExporter(animation));
            var results = await session.RunAsync(outDir, new CUE4Parse_Conversion.Options.ExportOptions(
                meshFormat: CUE4Parse_Conversion.Options.EMeshFormat.ActorX, exportMaterials: false));
            foreach (var result in results)
                Console.WriteLine("EXPORTPSARAW " + name + " " + (result.Success ? "ok" : "fail " + result.Error) + " " +
                                  string.Join(",", result.DiskFilePaths ?? []));
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("additiveprobe"))
        {
            var listPath = Path.Combine(outDir, "additive-invalid.txt");
            if (!File.Exists(listPath)) { Console.WriteLine("ADDITIVEPROBE missing " + listPath); return 2; }
            foreach (var file in File.ReadAllLines(listPath))
            {
                var package = file.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) ? file[..^".uasset".Length] : file;
                if (!vm.Provider.TryLoadPackageObject(package, out UObject asset) ||
                    asset is not CUE4Parse.UE4.Assets.Exports.Animation.UAnimSequence sequence) continue;
                var refName = sequence.RefPoseSeq?.Name.Text ?? "null";
                Console.WriteLine($"ADDITIVEPROBE {sequence.Name} type={sequence.AdditiveAnimType} " +
                                  $"refType={sequence.RefPoseType} ref={refName} frame={sequence.RefFrameIndex} " +
                                  $"frames={sequence.NumFrames} length={sequence.SequenceLength:0.####} self={refName == sequence.Name}");
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("charload"))
        {
            var listPath = Path.Combine(outDir, "char-anim-files.txt");
            if (!File.Exists(listPath)) { Console.WriteLine("CHARLOAD missing " + listPath); return 2; }
            var files = File.ReadAllLines(listPath);
            var rows = new List<string>();
            var counts = new Dictionary<string, int>();
            var additive = 0;
            var failed = 0;
            var index = 0;
            foreach (var file in files)
            {
                index++;
                var package = file[..^".uasset".Length];
                var name = package[(package.LastIndexOf('/') + 1)..];
                try
                {
                    if (!vm.Provider.TryLoadPackageObject(package, out UObject asset)) { failed++; rows.Add(name + "|MISSING"); continue; }
                    var type = asset.ExportType;
                    counts[type] = counts.GetValueOrDefault(type) + 1;
                    var extra = "";
                    if (asset is CUE4Parse.UE4.Assets.Exports.Animation.UAnimSequence sequence)
                    {
                        extra = "|frames=" + sequence.NumFrames + "|additive=" + sequence.AdditiveAnimType +
                                "|ref=" + sequence.RefPoseType;
                        if (sequence.AdditiveAnimType != CUE4Parse.UE4.Assets.Exports.Animation.EAdditiveAnimationType.AAT_None) additive++;
                    }
                    else if (asset is CUE4Parse.UE4.Assets.Exports.Animation.UAnimMontage montage)
                    {
                        extra = "|segments=" + montage.SlotAnimTracks.Sum(t => t.AnimTrack?.AnimSegments?.Length ?? 0);
                    }
                    rows.Add(name + "|" + type + extra);
                }
                catch (Exception ex)
                {
                    failed++; rows.Add(name + "|ERROR|" + ex.Message);
                }
                if (index % 500 == 0) Console.WriteLine("CHARLOAD_PROGRESS " + index + "/" + files.Length);
            }
            File.WriteAllLines(Path.Combine(outDir, "char-anims.tsv"), rows);
            Console.WriteLine("CHARLOAD_TOTAL " + files.Length + " failed=" + failed + " additive=" + additive);
            foreach (var (type, count) in counts.OrderByDescending(c => c.Value))
                Console.WriteLine("CHARLOAD_TYPE " + type + " " + count);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("skinprobe"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "skinprobe").Skip(1).ToList();
            foreach (var skinPath in ValorantPorting.Export.AssetCatalog.WeaponSkins(vm.AssetDataBuffers)
                         .Where(p => terms.Count == 0 || terms.Any(t => p.Contains(t, StringComparison.OrdinalIgnoreCase))))
            {
                try
                {
                    var cls = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(skinPath + "_C");
                    var cdo = cls?.ClassDefaultObject.Load();
                    if (cdo == null) { Console.WriteLine("SKINPROBE_FAIL load " + skinPath); continue; }
                    var chromas = cdo.GetOrDefault("Chromas", Array.Empty<UObject>());
                    var chroma = chromas.FirstOrDefault(c => c is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass &&
                                                            c.Name.Contains("Standard", StringComparison.OrdinalIgnoreCase))
                                 ?? chromas.FirstOrDefault(c => c is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass);
                    var exportData = await ValorantPorting.Export.ExportData.Create(cdo, EAssetType.Weapon, chroma,
                        new ExportChoices(null, ECharacterModels.All), cdo);
                    var parts = exportData.Parts;
                    var meshes = parts.Count(p => !string.IsNullOrEmpty(p.MeshPath));
                    var materials = parts.Sum(p => p.Materials.Concat(p.OverrideMaterials).Concat(p.StyleMaterials)
                        .Count(m => !string.IsNullOrEmpty(m.MaterialPath)));
                    var passed = parts.Count > 0 && meshes == parts.Count && materials > 0;
                    Console.WriteLine("SKINPROBE " + (passed ? "PASS" : "FAIL") + " " + (cdo.Name ?? skinPath) +
                                      " parts=" + parts.Count + " meshes=" + meshes + " materials=" + materials +
                                      " chroma=" + (chroma?.Name ?? "null"));
                    if (!passed)
                        foreach (var part in parts)
                            Console.WriteLine("  PART " + part.MeshName + " path=" + (part.MeshPath ?? "null") +
                                              " materials=" + (part.Materials.Count + part.OverrideMaterials.Count + part.StyleMaterials.Count));
                }
                catch (Exception ex)
                {
                    Console.WriteLine("SKINPROBE_FAIL export " + skinPath + " " + ex.Message);
                }
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("agentaudit"))
        {
            var agents = ValorantPorting.Export.AssetCatalog.Characters(vm.AssetDataBuffers);
            var failures = new List<string>();
            int ok = 0, fp = 0, tp = 0;
            foreach (var agentPath in agents)
            {
                Console.WriteLine("AGENTAUDIT " + agentPath);
                try
                {
                    var cls = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(agentPath + "_C");
                    var agentCdo = cls?.ClassDefaultObject.Load();
                    if (agentCdo == null) { failures.Add(agentPath + "|load"); continue; }
                    var characterObject = agentCdo.GetOrDefault<UObject>("Character");
                    var character = characterObject is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass characterClass
                        ? characterClass.ClassDefaultObject.Load() : characterObject;
                    if (character == null) { failures.Add(agentPath + "|character"); continue; }
                    var agentData = ValorantPorting.Export.ExportData.Create(character, EAssetType.Character, agentCdo,
                        new ExportChoices(null, ECharacterModels.FirstPerson | ECharacterModels.ThirdPerson), agentCdo).GetAwaiter().GetResult();
                    if (agentData.Parts.Count == 0) { failures.Add(agentPath + "|no-parts"); continue; }
                    foreach (var part in agentData.Parts)
                    {
                        if (string.IsNullOrEmpty(part.MeshPath)) { failures.Add(agentPath + "|mesh:" + part.MeshName); continue; }
                        var materials = part.Materials.Concat(part.OverrideMaterials).Concat(part.StyleMaterials).ToList();
                        if (materials.Count == 0) { failures.Add(agentPath + "|no-materials:" + part.MeshName); continue; }
                        foreach (var material in materials)
                            if (string.IsNullOrEmpty(material.MaterialPath)) failures.Add(agentPath + "|material:" + material.MaterialName);
                        if (part.MeshName.StartsWith("FP_", StringComparison.OrdinalIgnoreCase)) fp++;
                        if (part.MeshName.StartsWith("TP_", StringComparison.OrdinalIgnoreCase)) tp++;
                    }
                    ok++;
                }
                catch (Exception ex) { failures.Add(agentPath + "|" + ex.Message); }
            }
            Console.WriteLine("AGENTAUDIT_TOTAL agents=" + agents.Count + " ok=" + ok + " fp_parts=" + fp + " tp_parts=" + tp +
                              " failures=" + failures.Count);
            foreach (var failure in failures.Take(30)) Console.WriteLine("AGENTAUDIT_FAIL " + failure);
            File.WriteAllLines(Path.Combine(outDir, "agentaudit-failures.txt"), failures);
            return failures.Count == 0 ? 0 : 1;
        }

        if (args.Contains("animrelations"))
        {
            var terms = args.SkipWhile(a => a != "animrelations").Skip(1).ToList();
            var agentTerm = terms.FirstOrDefault() ?? "Wushu";
            var skinTerm = terms.Skip(1).FirstOrDefault() ?? "Hellfire";
            var agentPath = AssetCatalog.Characters(vm.AssetDataBuffers)
                .FirstOrDefault(path => path.Contains(agentTerm, StringComparison.OrdinalIgnoreCase));
            var skinPath = AssetCatalog.WeaponSkins(vm.AssetDataBuffers)
                .FirstOrDefault(path => path.Contains(skinTerm, StringComparison.OrdinalIgnoreCase));
            var indexPath = Path.Combine(outDir, "animation-index.json");
            var index = AnimationIndex.TryLoadCurrent(indexPath, vm.Provider, MapExport.LastGameUpdate());
            var catalog = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers, index?.Entries);
            var catalogKeys = catalog.Select(item =>
                    AssetIndex.NormalizePackagePath(item.ObjectPath) + "|" + item.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            static string RelationKey(string objectPath)
            {
                var dot = objectPath.LastIndexOf('.');
                var package = dot > 0 ? objectPath[..dot] : objectPath;
                var name = dot > 0 ? objectPath[(dot + 1)..] : "";
                return AssetIndex.NormalizePackagePath(package) + "|" + name;
            }

            var agent = agentPath == null ? null : AnimationRelationships.ForAgent(vm.Provider, agentPath);
            var weapon = skinPath == null ? null : AnimationRelationships.ForWeapon(vm.Provider, skinPath);
            var missing = (agent?.Entries ?? new()).Concat(weapon?.Entries ?? new())
                .Where(entry => !catalogKeys.Contains(RelationKey(entry.ObjectPath)))
                .Select(entry => entry.ObjectPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var output = new
            {
                Agent = agent == null ? null : new
                {
                    agent.Owner,
                    agent.Source,
                    agent.Summary,
                    agent.AnimClasses,
                    Entries = agent.Entries,
                },
                Weapon = weapon == null ? null : new
                {
                    weapon.Owner,
                    weapon.Source,
                    weapon.Summary,
                    Entries = weapon.Entries,
                },
                Missing = missing,
                Catalog = catalog.Count,
            };
            var outputPath = Path.Combine(outDir, "animrelations.json");
            File.WriteAllText(outputPath, JsonConvert.SerializeObject(output, Formatting.Indented));
            if (agent != null)
            {
                Console.WriteLine("ANIMRELATIONS_AGENT " + agent.Owner + " slots=" + agent.Entries.Count +
                                  " anim_classes=" + agent.AnimClasses.Count + " | " + agent.Summary);
                foreach (var entry in agent.Entries.Take(8))
                    Console.WriteLine("  AGENT_SLOT " + entry.Map + " / " + entry.Slot + " -> " + entry.ObjectPath);
            }
            if (weapon != null)
            {
                Console.WriteLine("ANIMRELATIONS_WEAPON " + weapon.Owner + " slots=" + weapon.Entries.Count +
                                  " | " + weapon.Summary);
                foreach (var entry in weapon.Entries.Take(8))
                    Console.WriteLine("  WEAPON_SLOT " + entry.Map + " / " + entry.Slot + " -> " + entry.ObjectPath);
            }
            Console.WriteLine("ANIMRELATIONS_MISSING " + missing.Count + " wrote=" + outputPath);
            return agent != null || weapon != null ? 0 : 1;
        }

        if (args.Contains("animstateaudit"))
        {
            static string Key(string objectPath)
            {
                var dot = objectPath.LastIndexOf('.');
                var package = dot > 0 ? objectPath[..dot] : objectPath;
                var name = dot > 0 ? objectPath[(dot + 1)..] : "";
                return AssetIndex.NormalizePackagePath(package) + "|" + name;
            }

            var indexPath = Path.Combine(outDir, "animation-index.json");
            var index = AnimationIndex.TryLoadCurrent(indexPath, vm.Provider, MapExport.LastGameUpdate());
            var catalog = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers, index?.Entries);
            var catalogKeys = catalog.Select(item => Key(item.ObjectPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var agents = new List<object>();
            var totalRefs = 0;
            var totalMissing = 0;
            foreach (var agentPath in AssetCatalog.Characters(vm.AssetDataBuffers))
            {
                try
                {
                    var agentClass = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(agentPath + "_C");
                    var agentCdo = agentClass?.ClassDefaultObject.Load();
                    if (agentCdo == null) continue;
                    if (!agentCdo.TryGetValue(out CUE4Parse.UE4.Objects.UObject.FSoftObjectPath characterPath, "Character")) continue;
                    if (!characterPath.TryLoad(vm.Provider, out CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass? characterClass) ||
                        characterClass == null) continue;
                    var characterCdo = characterClass.ClassDefaultObject.Load();
                    if (characterCdo == null) continue;
                    var package = characterClass.GetPathName();
                    package = package[..package.LastIndexOf('.')];
                    var state = vm.Provider.LoadPackageObjects(package)
                        .FirstOrDefault(export => export.Name == "AnimationState_GEN_VARIABLE");
                    if (state == null) continue;

                    var maps = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                    foreach (var property in state.Properties)
                    {
                        if (property.Tag?.GenericValue is not CUE4Parse.UE4.Assets.Objects.UScriptMap scriptMap) continue;
                        if (!property.Name.Text.StartsWith("Anims", StringComparison.OrdinalIgnoreCase)) continue;
                        var refs = new List<string>();
                        foreach (var (mapKey, mapValue) in scriptMap.Properties)
                        {
                            var value = mapValue?.GenericValue;
                            var refPath = value switch
                            {
                                CUE4Parse.UE4.Objects.UObject.FPackageIndex packageIndex =>
                                    packageIndex.ResolvedObject?.GetPathName() ?? packageIndex.Name,
                                CUE4Parse.UE4.Objects.UObject.FSoftObjectPath softPath => softPath.AssetPathName.Text,
                                UObject obj => obj.GetPathName(),
                                _ => null,
                            };
                            if (!string.IsNullOrEmpty(refPath)) refs.Add(refPath);
                        }
                        maps[property.Name.Text] = refs;
                    }

                    var missing = maps.Values.SelectMany(paths => paths)
                        .Where(missingPath => !catalogKeys.Contains(Key(missingPath)))
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    totalRefs += maps.Values.Sum(paths => paths.Count);
                    totalMissing += missing.Count;
                    agents.Add(new
                    {
                        Agent = agentPath,
                        Character = characterClass.GetPathName(),
                        Maps = maps.ToDictionary(pair => pair.Key, pair => pair.Value),
                        Missing = missing,
                    });
                    Console.WriteLine("ANIMSTATE " + agentPath[(agentPath.LastIndexOf('/') + 1)..] +
                                      " maps=" + string.Join(",", maps.Select(pair => pair.Key + ":" + pair.Value.Count)) +
                                      " missing=" + missing.Count);
                    foreach (var missingPath in missing.Take(10)) Console.WriteLine("  ANIMSTATE_MISSING " + missingPath);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("ANIMSTATE_FAIL " + agentPath + " " + ex.Message);
                }
            }

            var outputPath = Path.Combine(outDir, "animstateaudit.json");
            File.WriteAllText(outputPath, JsonConvert.SerializeObject(new
            {
                Agents = agents.Count,
                References = totalRefs,
                Missing = totalMissing,
                Catalog = catalog.Count,
                Indexed = index?.Entries.Count ?? 0,
                Rows = agents,
            }, Formatting.Indented));
            Console.WriteLine("ANIMSTATE_TOTAL agents=" + agents.Count + " refs=" + totalRefs +
                              " missing=" + totalMissing + " catalog=" + catalog.Count +
                              " indexed=" + (index?.Entries.Count ?? 0) + " wrote=" + outputPath);
            return 0;
        }

        if (args.Contains("weaponaudit"))
        {
            static string WeaponKey(string objectPath)
            {
                var dot = objectPath.LastIndexOf('.');
                var package = dot > 0 ? objectPath[..dot] : objectPath;
                var name = dot > 0 ? objectPath[(dot + 1)..] : "";
                return AssetIndex.NormalizePackagePath(package) + "|" + name;
            }

            var indexPath = Path.Combine(outDir, "animation-index.json");
            var index = AnimationIndex.TryLoadCurrent(indexPath, vm.Provider, MapExport.LastGameUpdate());
            var catalog = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers, index?.Entries);
            var catalogKeys = catalog.Select(item => WeaponKey(item.ObjectPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var families = new List<object>();
            var totalSlots = 0;
            var totalRefs = 0;
            var totalMissing = 0;
            foreach (var family in AssetCatalog.WeaponFamilies(vm.AssetDataBuffers))
            {
                var skinPath = family.Skins.FirstOrDefault();
                if (skinPath == null) continue;
                try
                {
                    var skinClass = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(skinPath + "_C");
                    var skinCdo = skinClass?.ClassDefaultObject.Load();
                    if (skinCdo == null) continue;
                    if (!skinCdo.TryGetValue(out CUE4Parse.UE4.Objects.UObject.FSoftObjectPath equippablePath, "Equippable")) continue;
                    if (!equippablePath.TryLoad(vm.Provider, out CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass? equippableClass) ||
                        equippableClass == null) continue;
                    var equippableCdo = equippableClass.ClassDefaultObject.Load();
                    if (equippableCdo == null) continue;
                    // Skin -> primary asset -> weapon class. Some skins point straight at the weapon class.
                    if (!equippableCdo.Properties.Any(property =>
                            property.Name.Text.StartsWith("CharacterAnims", StringComparison.OrdinalIgnoreCase)) &&
                        equippableCdo.TryGetValue(out CUE4Parse.UE4.Objects.UObject.FSoftObjectPath weaponPath, "Equippable") &&
                        weaponPath.TryLoad(vm.Provider, out CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass? weaponClass) &&
                        weaponClass != null)
                    {
                        equippableClass = weaponClass;
                        equippableCdo = weaponClass.ClassDefaultObject.Load();
                        if (equippableCdo == null) continue;
                    }

                    var maps = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                    foreach (var property in equippableCdo.Properties)
                    {
                        if (property.Tag?.GenericValue is not CUE4Parse.UE4.Assets.Objects.UScriptMap scriptMap) continue;
                        if (!property.Name.Text.StartsWith("CharacterAnims", StringComparison.OrdinalIgnoreCase)) continue;
                        var refs = new List<string>();
                        foreach (var (mapKey, mapValue) in scriptMap.Properties)
                        {
                            var value = mapValue?.GenericValue;
                            var refPath = value switch
                            {
                                CUE4Parse.UE4.Objects.UObject.FPackageIndex packageIndex =>
                                    packageIndex.ResolvedObject?.GetPathName() ?? packageIndex.Name,
                                CUE4Parse.UE4.Objects.UObject.FSoftObjectPath softPath => softPath.AssetPathName.Text,
                                UObject obj => obj.GetPathName(),
                                _ => null,
                            };
                            if (!string.IsNullOrEmpty(refPath)) refs.Add(refPath);
                        }
                        maps[property.Name.Text] = refs;
                    }

                    var missing = maps.Values.SelectMany(paths => paths)
                        .Where(missingPath => !catalogKeys.Contains(WeaponKey(missingPath)))
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    totalSlots += maps.Values.Sum(paths => paths.Count);
                    totalRefs += maps.Values.Sum(paths => paths.Count);
                    totalMissing += missing.Count;
                    families.Add(new
                    {
                        Family = family.Key,
                        Skin = skinPath,
                        Equippable = equippableClass.GetPathName(),
                        Maps = maps.ToDictionary(pair => pair.Key, pair => pair.Value),
                        Missing = missing,
                    });
                    Console.WriteLine("WEAPONAUDIT " + family.Key + " maps=" +
                                      string.Join(",", maps.Select(pair => pair.Key + ":" + pair.Value.Count)) +
                                      " missing=" + missing.Count);
                    foreach (var missingPath in missing.Take(8)) Console.WriteLine("  WEAPONAUDIT_MISSING " + missingPath);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("WEAPONAUDIT_FAIL " + family.Key + " " + ex.Message);
                }
            }

            var outputPath = Path.Combine(outDir, "weaponaudit.json");
            File.WriteAllText(outputPath, JsonConvert.SerializeObject(new
            {
                Families = families.Count,
                Slots = totalSlots,
                References = totalRefs,
                Missing = totalMissing,
                Catalog = catalog.Count,
                Rows = families,
            }, Formatting.Indented));
            Console.WriteLine("WEAPONAUDIT_TOTAL families=" + families.Count + " slots=" + totalSlots +
                              " refs=" + totalRefs + " missing=" + totalMissing + " wrote=" + outputPath);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("exportaudit"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "exportaudit").Skip(1).ToList();
            var baseOnly = terms.RemoveAll(t => t.Equals("base", StringComparison.OrdinalIgnoreCase)) > 0;
            var range = terms.FirstOrDefault(t => t.Contains(':') && t.Split(':') is { Length: 2 } parts &&
                                                  int.TryParse(parts[0], out _) && int.TryParse(parts[1], out _));
            terms.RemoveAll(t => t == range);
            var skins = ValorantPorting.Export.AssetCatalog.WeaponSkins(vm.AssetDataBuffers)
                .Where(p => terms.Count == 0 || terms.Any(t => p.Contains(t, StringComparison.OrdinalIgnoreCase))).ToList();
            if (range is not null)
            {
                var parts = range.Split(':');
                var start = Math.Max(0, int.Parse(parts[0]));
                var end = Math.Min(skins.Count, int.Parse(parts[1]));
                skins = skins.Skip(start).Take(Math.Max(0, end - start)).ToList();
            }
            var failures = new List<string>();
            int exports = 0, skinsOk = 0, levels = 0, chromas = 0;
            static string? Validate(UObject cdo, UObject? style, int? level, string label)
            {
                try
                {
                    var data = ValorantPorting.Export.ExportData.Create(cdo, EAssetType.Weapon, style,
                        new ExportChoices(level, ECharacterModels.All), cdo).GetAwaiter().GetResult();
                    if (data.Parts.Count == 0) return label + "|no-parts";
                    foreach (var part in data.Parts)
                    {
                        if (string.IsNullOrEmpty(part.MeshPath)) return label + "|mesh:" + part.MeshName;
                        var materials = part.Materials.Concat(part.OverrideMaterials).Concat(part.StyleMaterials).ToList();
                        if (materials.Count == 0) return label + "|no-materials:" + part.MeshName;
                        foreach (var material in materials)
                            if (string.IsNullOrEmpty(material.MaterialPath))
                                return label + "|material:" + material.MaterialName;
                    }
                    return null;
                }
                catch (Exception ex) { return label + "|" + ex.Message; }
            }

            var index = 0;
            foreach (var skinPath in skins)
            {
                index++;
                try
                {
                    var cls = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(skinPath + "_C");
                    var cdo = cls?.ClassDefaultObject.Load();
                    if (cdo == null) { failures.Add(skinPath + "|skin-load"); continue; }
                    var levelsArray = cdo.GetOrDefault("Levels", Array.Empty<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>());
                    var chromasArray = cdo.GetOrDefault("Chromas", Array.Empty<UObject>());
                    var standard = chromasArray.FirstOrDefault(c => c is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass &&
                                                                   c.Name.Contains("Standard", StringComparison.OrdinalIgnoreCase))
                                   ?? chromasArray.FirstOrDefault(c => c is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass);
                    var maxLevel = Array.FindLastIndex(levelsArray, l => l != null);
                    Console.WriteLine("EXPORTAUDIT_SKIN " + index + "/" + skins.Count + " " + skinPath);
                    // every skin: standard chroma at its max level
                    var error = Validate(cdo, standard, maxLevel >= 0 ? maxLevel : null, skinPath + "|base");
                    exports++;
                    if (error != null) failures.Add(error); else skinsOk++;
                    if (!baseOnly)
                    {
                        // every registered level, standard chroma
                        for (var i = 0; i < levelsArray.Length; i++)
                        {
                            if (levelsArray[i] == null) continue;
                            levels++;
                            error = Validate(cdo, standard, i, skinPath + "|level" + (i + 1));
                            exports++;
                            if (error != null) failures.Add(error);
                        }
                        // every registered chroma, max level
                        foreach (var chroma in chromasArray)
                        {
                            if (chroma is not CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass) continue;
                            chromas++;
                            error = Validate(cdo, chroma, maxLevel >= 0 ? maxLevel : null, skinPath + "|" + chroma.Name);
                            exports++;
                            if (error != null) failures.Add(error);
                        }
                    }
                }
                catch (Exception ex) { failures.Add(skinPath + "|skin|" + ex.Message); }
                if (index % 50 == 0)
                    Console.WriteLine("EXPORTAUDIT_PROGRESS skins=" + index + "/" + skins.Count + " exports=" + exports + " failures=" + failures.Count);
            }
            Console.WriteLine("EXPORTAUDIT_TOTAL skins=" + skins.Count + " skins_ok=" + skinsOk + " levels=" + levels +
                              " chromas=" + chromas + " exports=" + exports + " failures=" + failures.Count);
            foreach (var failure in failures.Take(40)) Console.WriteLine("EXPORTAUDIT_FAIL " + failure);
            File.WriteAllLines(Path.Combine(outDir, "exportaudit-failures.txt"), failures);
            return failures.Count == 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("skindebug"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "skindebug").Skip(1).ToList();
            foreach (var skinPath in ValorantPorting.Export.AssetCatalog.WeaponSkins(vm.AssetDataBuffers)
                         .Where(p => terms.Count == 0 || terms.Any(t => p.Contains(t, StringComparison.OrdinalIgnoreCase))))
            {
                Console.WriteLine("SKINDEBUG " + skinPath);
                var cls = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(skinPath + "_C");
                var cdo = cls?.ClassDefaultObject.Load();
                if (cdo == null) { Console.WriteLine("  CDO null"); continue; }
                var levels = cdo.GetOrDefault("Levels", Array.Empty<UObject>());
                var chromas = cdo.GetOrDefault("Chromas", Array.Empty<UObject>());
                Console.WriteLine("  LEVELS " + levels.Length);
                foreach (var level in levels)
                {
                    Console.WriteLine("    " + (level?.Name ?? "null") + " :: " + (level?.ExportType ?? "null"));
                    if (level is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass levelClass)
                    {
                        try { Console.WriteLine("      CDO " + (levelClass.ClassDefaultObject.Load()?.Name ?? "null")); }
                        catch (Exception ex) { Console.WriteLine("      CDO_ERROR " + ex.Message); }
                    }
                }
                Console.WriteLine("  CHROMAS " + chromas.Length);
                foreach (var chroma in chromas)
                {
                    Console.WriteLine("    " + (chroma?.Name ?? "null") + " :: " + (chroma?.ExportType ?? "null"));
                    if (chroma is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass chromaClass)
                    {
                        try { Console.WriteLine("      CDO " + (chromaClass.ClassDefaultObject.Load()?.Name ?? "null")); }
                        catch (Exception ex) { Console.WriteLine("      CDO_ERROR " + ex.Message); }
                    }
                }
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("skinrefs"))
        {
            var skins = ValorantPorting.Export.AssetCatalog.WeaponSkins(vm.AssetDataBuffers);
            Console.WriteLine("SKINREFS_SKINS " + skins.Count);
            int skinsOk = 0, skinFail = 0, levelsOk = 0, levelFail = 0, levelNull = 0,
                chromasOk = 0, chromaFail = 0, chromaNull = 0;
            var failures = new List<string>();
            var index = 0;
            foreach (var skinPath in skins)
            {
                index++;
                try
                {
                    var cls = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(skinPath + "_C");
                    var cdo = cls?.ClassDefaultObject.Load();
                    if (cdo == null) { skinFail++; failures.Add(skinPath + "|skin|load"); continue; }
                    var levels = cdo.GetOrDefault("Levels", Array.Empty<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>());
                    var chromas = cdo.GetOrDefault("Chromas", Array.Empty<UObject>());
                    if (levels.Length == 0) { skinFail++; failures.Add(skinPath + "|skin|no-levels"); }
                    else skinsOk++;
                    foreach (var level in levels)
                    {
                        if (level is null) { levelNull++; continue; }
                        try
                        {
                            var levelCdo = level.ClassDefaultObject?.Load();
                            if (levelCdo == null) { levelFail++; failures.Add(skinPath + "|level|load"); }
                            else levelsOk++;
                        }
                        catch (Exception ex) { levelFail++; failures.Add(skinPath + "|level|" + ex.Message); }
                    }
                    foreach (var chroma in chromas)
                    {
                        if (chroma is null) { chromaNull++; continue; }
                        try
                        {
                            if (chroma is not CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass chromaClass)
                            { chromaFail++; failures.Add(skinPath + "|chroma|not-class"); continue; }
                            var chromaCdo = chromaClass.ClassDefaultObject?.Load();
                            if (chromaCdo == null) { chromaFail++; failures.Add(skinPath + "|chroma|load"); }
                            else chromasOk++;
                        }
                        catch (Exception ex) { chromaFail++; failures.Add(skinPath + "|chroma|" + ex.Message); }
                    }
                }
                catch (Exception ex) { skinFail++; failures.Add(skinPath + "|skin|" + ex.Message); }
                if (index % 500 == 0) Console.WriteLine("SKINREFS_PROGRESS " + index + "/" + skins.Count);
            }
            Console.WriteLine("SKINREFS_TOTAL skins_ok=" + skinsOk + " skin_fail=" + skinFail + " levels_ok=" + levelsOk +
                              " level_fail=" + levelFail + " level_null=" + levelNull + " chromas_ok=" + chromasOk +
                              " chroma_fail=" + chromaFail + " chroma_null=" + chromaNull);
            foreach (var failure in failures.Take(30)) Console.WriteLine("SKINREFS_FAIL " + failure);
            Directory.CreateDirectory(outDir);
            File.WriteAllLines(Path.Combine(outDir, "skinrefs-failures.txt"), failures);
            return skinFail + levelFail + chromaFail == 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("assetclasses"))
        {
            var byClass = vm.AssetDataBuffers
                .Where(a => a?.AssetClass.Text is { Length: > 0 })
                .GroupBy(a => a.AssetClass.Text)
                .OrderByDescending(g => g.Count())
                .Select(g => new { Class = g.Key, Count = g.Count(), Examples = g.Select(a => a.ObjectPath).Take(3).ToList() })
                .ToList();
            var byType = vm.AssetDataBuffers
                .Where(a => a?.TagsAndValues != null)
                .SelectMany(a => a.TagsAndValues.Where(t => t.Key.PlainText == "PrimaryAssetType").Select(t => t.Value))
                .GroupBy(t => t).OrderByDescending(g => g.Count())
                .Select(g => new { Type = g.Key, Count = g.Count() }).ToList();
            Console.WriteLine("ASSETCLASSES_CLASSES " + byClass.Count + " PRIMARY_TYPES " + byType.Count);
            foreach (var row in byClass.Take(60))
                Console.WriteLine("ASSETCLASS " + row.Class + " " + row.Count + " | " + string.Join(" ; ", row.Examples));
            foreach (var row in byType.Take(60))
                Console.WriteLine("ASSETTYPE " + row.Type + " " + row.Count);
            var output = new { Classes = byClass, PrimaryTypes = byType };
            File.WriteAllText(Path.Combine(outDir, "asset-census.json"), JsonConvert.SerializeObject(output, Formatting.Indented));
            Console.WriteLine("ASSETCLASSES_WROTE " + Path.Combine(outDir, "asset-census.json"));
            return 0;
        }

        if (args.Contains("classscan"))
        {
            var terms = args.SkipWhile(a => a != "classscan").Skip(1).ToList();
            var maxPackages = 20000;
            if (terms.Count > 0 && int.TryParse(terms[0], out var parsedMax)) { maxPackages = parsedMax; terms.RemoveAt(0); }
            var filter = terms.FirstOrDefault() ?? "";
            var keys = MetadataIndex.PackageKeys(vm.Provider, filter).ToList();
            if (maxPackages > 0 && keys.Count > maxPackages) keys = keys.Take(maxPackages).ToList();

            // classscan shares the single MetadataIndex header pass; only the key filter differs from the catalog build.
            var scan = MetadataIndex.Scan(vm.Provider, keys, false, (done, total) =>
            {
                if (done % 5000 == 0 || done == total) Console.WriteLine("CLASSCAN_PROGRESS " + done + "/" + total);
            });
            var rows = scan.ClassCounts.OrderByDescending(pair => pair.Value)
                .Select(pair => new
                {
                    Class = pair.Key,
                    Count = pair.Value,
                    Example = scan.ClassExamples.GetValueOrDefault(pair.Key, ""),
                }).ToList();
            var animOutside = scan.Animations
                .Where(entry => !entry.Package.Contains("/anim", StringComparison.OrdinalIgnoreCase))
                .GroupBy(entry => entry.Package, StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => new
                {
                    Package = group.Key,
                    Asset = group.First().Class + ":" + group.First().Name,
                }).ToList();
            var summary = new
            {
                Filter = filter,
                Limit = maxPackages,
                Packages = keys.Count,
                Scanned = scan.Scanned,
                Assets = scan.Assets,
                Classes = rows.Count,
                Failed = scan.Failed,
                AnimationOutsideAnimPaths = animOutside,
                ClassRows = rows,
                Failures = scan.Failures,
            };
            Directory.CreateDirectory(outDir);
            var suffix = string.IsNullOrEmpty(filter) ? "all" : ExportManifest.SafeName(filter.Replace('/', '_'));
            var outputPath = Path.Combine(outDir, "classscan-" + suffix + ".json");
            File.WriteAllText(outputPath, JsonConvert.SerializeObject(summary, Formatting.Indented));
            Console.WriteLine("CLASSCAN packages=" + keys.Count + " scanned=" + scan.Scanned + " assets=" + scan.Assets +
                              " classes=" + rows.Count + " failed=" + scan.Failed + " errors=" + scan.Errors.Count +
                              " anim_outside_anim=" + animOutside.Count + " wrote=" + outputPath);
            foreach (var error in scan.Errors.Take(5)) Console.WriteLine("CLASSCAN_ERROR " + error.Describe());
            foreach (var row in rows.Take(40)) Console.WriteLine("CLASSCAN_CLASS " + row.Class + " " + row.Count + " | " + row.Example);
            foreach (var item in animOutside.Take(20)) Console.WriteLine("CLASSCAN_ANIM_OUTSIDE " + item.Package + " | " + item.Asset);
            return scan.Failed == 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("charcount"))
        {
            var charAnimFiles = vm.Provider.Files.Keys
                .Where(p => p.Contains("/Characters/", StringComparison.OrdinalIgnoreCase) &&
                            p.Contains("/Anims/", StringComparison.OrdinalIgnoreCase) &&
                            p.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
            Directory.CreateDirectory(outDir);
            File.WriteAllLines(Path.Combine(outDir, "char-anim-files.txt"), charAnimFiles);
            Console.WriteLine("CHAR_ANIM_FILES " + charAnimFiles.Count);
            foreach (var pattern in new[] { "Walk", "CrouchWalk", "CrouchIdle", "CrouchIn", "CrouchOut", "Jump", "JumpLand",
                                            "Run", "Turn", "Fall", "Slide", "Death", "Spawn", "Idle" })
                Console.WriteLine("CHAR_ANIM_CATEGORY " + pattern + " " +
                                  charAnimFiles.Count(p => p.Contains(pattern, StringComparison.OrdinalIgnoreCase)));
            var roots = charAnimFiles.GroupBy(p => p.Split('/')[3]).OrderByDescending(g => g.Count())
                .Select(g => g.Key + "=" + g.Count());
            Console.WriteLine("CHAR_ANIM_AGENTS " + string.Join(" ", roots));
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("graph"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "graph").Skip(1).ToList();
            var maxPackages = 5000;
            if (terms.Count > 0 && int.TryParse(terms[0], out var parsedMax))
            {
                maxPackages = parsedMax;
                terms.RemoveAt(0);
            }
            var filter = terms.FirstOrDefault() ?? "";
            var allPackageKeys = vm.Provider.Files.Keys
                .Where(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
                .Where(key => string.IsNullOrEmpty(filter) || key.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (maxPackages > 0 && allPackageKeys.Count > maxPackages)
                allPackageKeys = allPackageKeys.Take(maxPackages).ToList();
            var canonicalPackages = new HashSet<string>(
                vm.Provider.Files.Keys.Where(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
                    .Select(AssetIndex.NormalizePackagePath).Where(path => path.Length > 0), StringComparer.OrdinalIgnoreCase);
            var nodes = new Dictionary<string, GraphNode>(StringComparer.OrdinalIgnoreCase);
            var edges = new List<GraphEdge>();
            var edgeKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var missing = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var classCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var failures = new List<string>();
            void AddEdge(string source, string target, string kind, string className = "", string objectName = "")
            {
                if (string.IsNullOrEmpty(target) || string.Equals(target, source, StringComparison.OrdinalIgnoreCase)) return;
                var key = source + "|" + target + "|" + kind + "|" + className;
                if (!edgeKeys.Add(key)) return;
                edges.Add(new GraphEdge { Source = source, Target = target, Kind = kind, ClassName = className, ObjectName = objectName });
            }
            void NoteMissing(string target)
            {
                if (string.IsNullOrEmpty(target) || target.StartsWith("/Script", StringComparison.OrdinalIgnoreCase)) return;
                if (canonicalPackages.Contains(target)) return;
                missing[target] = missing.GetValueOrDefault(target) + 1;
            }

            var indexPath = Path.Combine(outDir, "asset-index.json");
            var indexResult = AssetIndex.LoadOrBuild(vm.Provider, indexPath, allPackageKeys, MapExport.LastGameUpdate(),
                (done, total) =>
                {
                    if (done % 1000 == 0 || done == total)
                        Console.WriteLine("GRAPH_INDEX_PROGRESS " + done + "/" + total);
                });
            foreach (var key in allPackageKeys)
            {
                var packagePath = AssetIndex.NormalizePackagePath(key);
                if (!indexResult.Index.Packages.TryGetValue(packagePath, out var record))
                {
                    failures.Add(key);
                    continue;
                }
                var node = new GraphNode
                {
                    Path = packagePath,
                    Exports = record.Exports,
                    Imports = record.Imports,
                    Assets = record.Assets,
                    SoftPaths = record.SoftPaths,
                };
                foreach (var (className, count) in record.Classes)
                {
                    node.Classes[className] = node.Classes.GetValueOrDefault(className) + count;
                    classCounts[className] = classCounts.GetValueOrDefault(className) + count;
                }
                foreach (var edge in record.Edges)
                {
                    AddEdge(packagePath, edge.Target, edge.Kind, edge.ClassName, edge.ObjectName);
                    NoteMissing(edge.Target);
                }
                nodes[packagePath] = node;
            }
            failures.AddRange(indexResult.Failures);
            var adjacency = edges.Where(edge => nodes.ContainsKey(edge.Target))
                .GroupBy(edge => edge.Source, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.Select(edge => edge.Target)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList(), StringComparer.OrdinalIgnoreCase);
            var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var stack = new List<string>();
            var cycles = new List<List<string>>();
            void Visit(string node)
            {
                if (cycles.Count >= 50) return;
                state[node] = 1;
                stack.Add(node);
                foreach (var next in adjacency.GetValueOrDefault(node) ?? [])
                {
                    if (!state.TryGetValue(next, out var nextState))
                        Visit(next);
                    else if (nextState == 1)
                    {
                        var start = stack.FindIndex(item => item.Equals(next, StringComparison.OrdinalIgnoreCase));
                        if (start >= 0) cycles.Add(stack.Skip(start).Append(next).ToList());
                    }
                }
                stack.RemoveAt(stack.Count - 1);
                state[node] = 2;
            }
            foreach (var node in nodes.Keys)
                if (!state.ContainsKey(node)) Visit(node);
            var topClasses = classCounts.OrderByDescending(pair => pair.Value).Take(40)
                .Select(pair => new { Class = pair.Key, Count = pair.Value }).ToList();
            var topMissing = missing.OrderByDescending(pair => pair.Value).Take(40)
                .Select(pair => new { Package = pair.Key, Count = pair.Value }).ToList();
            static string PackageRoot(string path)
            {
                var second = path.IndexOf('/', 1);
                return second > 0 ? path[..second] : path;
            }
            var missingByRoot = missing.GroupBy(pair => PackageRoot(pair.Key))
                .OrderByDescending(group => group.Sum(pair => pair.Value))
                .Select(group => new { Root = group.Key, Packages = group.Count(), References = group.Sum(pair => pair.Value) })
                .ToList();
            var projectMissing = missing.Keys.Count(path =>
                !path.StartsWith("/Engine", StringComparison.OrdinalIgnoreCase) &&
                !path.StartsWith("/Script", StringComparison.OrdinalIgnoreCase));
            var summary = new
            {
                Filter = filter,
                Limit = maxPackages,
                CandidatePackages = allPackageKeys.Count,
                ScannedPackages = nodes.Count,
                FailedPackages = failures.Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                IndexCacheHits = indexResult.CacheHits,
                IndexCacheMisses = indexResult.CacheMisses,
                IndexCachePath = indexPath,
                Exports = nodes.Values.Sum(node => node.Exports),
                Imports = nodes.Values.Sum(node => node.Imports),
                Assets = nodes.Values.Sum(node => node.Assets),
                SoftPaths = nodes.Values.Sum(node => node.SoftPaths),
                Edges = edges.Count,
                MissingPackages = missing.Count,
                MissingProjectPackages = projectMissing,
                MissingByRoot = missingByRoot,
                Cycles = cycles.Count,
                TopClasses = topClasses,
                TopMissing = topMissing,
                Failures = failures.Take(40).ToList(),
            };
            Directory.CreateDirectory(outDir);
            var suffix = string.IsNullOrEmpty(filter) ? "all" : ExportManifest.SafeName(filter.Replace('/', '_'));
            var graphPath = Path.Combine(outDir, "graph-" + suffix + ".json");
            var edgePath = Path.Combine(outDir, "graph-" + suffix + ".edges.tsv");
            var cyclePath = Path.Combine(outDir, "graph-" + suffix + ".cycles.txt");
            File.WriteAllText(graphPath, JsonConvert.SerializeObject(new { Summary = summary, Nodes = nodes.Values.ToList() }, Formatting.Indented));
            File.WriteAllLines(edgePath, edges.Select(edge => edge.Source + "\t" + edge.Target + "\t" + edge.Kind + "\t" + edge.ClassName + "\t" + edge.ObjectName));
            File.WriteAllLines(cyclePath, cycles.Select(cycle => string.Join(" -> ", cycle)));
            Console.WriteLine("GRAPH " + JsonConvert.SerializeObject(summary));
            Console.WriteLine("GRAPH_WROTE " + graphPath + " " + edgePath + " " + cyclePath);
            return 0;
        }

        if (args.Contains("plan"))
        {
            var terms = args.SkipWhile(a => a != "plan").Skip(1).ToList();
            var rootArg = terms.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(rootArg))
            {
                Console.WriteLine("PLAN needs a package or object path");
                return 2;
            }
            var maxDepth = 12;
            if (terms.Count > 1 && int.TryParse(terms[1], out var parsedDepth)) maxDepth = Math.Max(0, parsedDepth);
            var maxPackages = 5000;
            if (terms.Count > 2 && int.TryParse(terms[2], out var parsedPackages)) maxPackages = Math.Max(0, parsedPackages);

            var plan = AssetIndex.Plan(vm.Provider, Path.Combine(outDir, "asset-index.json"), rootArg,
                maxDepth, maxPackages, MapExport.LastGameUpdate());
            if (!plan.RootFound)
            {
                Console.WriteLine("PLAN_ROOT_MISSING " + plan.Root);
                return 2;
            }

            var projectMissing = plan.Missing.Keys.Count(path => !path.StartsWith("/Engine", StringComparison.OrdinalIgnoreCase));
            var engineMissing = plan.Missing.Keys.Count(path => path.StartsWith("/Engine", StringComparison.OrdinalIgnoreCase));
            var summary = new
            {
                Root = plan.Root,
                MaxDepth = plan.MaxDepth,
                MaxPackages = plan.MaxPackages,
                Packages = plan.Packages.Count,
                Assets = plan.Assets.Count,
                Edges = plan.Packages.Sum(package => package.Edges.Count),
                Classes = plan.Classes,
                MissingProjectPackages = projectMissing,
                MissingEnginePackages = engineMissing,
                Missing = plan.Missing.OrderByDescending(pair => pair.Value).Take(100)
                    .Select(pair => new { Package = pair.Key, References = pair.Value }).ToList(),
                BackEdges = plan.BackEdges,
                Truncated = plan.Truncated,
                CacheHits = plan.CacheHits,
                CacheMisses = plan.CacheMisses,
                Failed = plan.Failed,
                Failures = plan.Failures.Take(40).ToList(),
            };
            Directory.CreateDirectory(outDir);
            var suffix = ExportManifest.SafeName(plan.Root.Trim('/').Replace('/', '_'));
            var planPath = Path.Combine(outDir, "plan-" + suffix + ".json");
            File.WriteAllText(planPath, JsonConvert.SerializeObject(new
            {
                Summary = summary,
                Packages = plan.Packages.Select(package => new
                {
                    package.Path,
                    package.Exports,
                    package.Imports,
                    package.Assets,
                    package.Classes,
                }),
                Assets = plan.Assets,
            }, Formatting.Indented));
            Console.WriteLine("PLAN " + JsonConvert.SerializeObject(summary));
            Console.WriteLine("PLAN_WROTE " + planPath);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("inventory"))
        {
            var rawTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var buffer in vm.AssetDataBuffers)
            {
                if (buffer?.TagsAndValues == null) continue;
                foreach (var tag in buffer.TagsAndValues)
                {
                    if (tag.Key.PlainText != "PrimaryAssetType") continue;
                    rawTypes[tag.Value] = rawTypes.GetValueOrDefault(tag.Value) + 1;
                }
            }

            var wanted = new[] { "CharacterDataAsset", "EquippableSkinDataAsset", "EquippableCharmDataAsset", "MapDataAsset", "Map" };
            var rows = new List<object>();
            foreach (var type in wanted)
            {
                var normalized = AssetCatalog.NormalizedPrimaryAssets(vm.AssetDataBuffers, type);
                rows.Add(new { Type = type, Raw = rawTypes.GetValueOrDefault(type), Unique = normalized.Count, Examples = normalized.Take(5).ToList() });
                Console.WriteLine("INVENTORY_TYPE " + type + " raw=" + rawTypes.GetValueOrDefault(type) + " unique=" + normalized.Count);
            }

            var skins = AssetCatalog.WeaponSkins(vm.AssetDataBuffers);
            var families = AssetCatalog.WeaponFamilies(vm.AssetDataBuffers);
            var characters = AssetCatalog.Characters(vm.AssetDataBuffers);
            var charms = AssetCatalog.Charms(vm.AssetDataBuffers);
            var mapAssets = AssetCatalog.MapAssets(vm.AssetDataBuffers);
            var mapWorlds = AssetCatalog.MapWorlds(vm.AssetDataBuffers);
            var mapWorldPackages = mapWorlds.Count(world =>
                vm.Provider.Files.ContainsKey("ShooterGame/Content/" + world["/Game/".Length..] + ".umap"));
            var animRegistry = vm.AssetDataBuffers.Count(a => a?.AssetClass.Text == "AnimSequence");
            var animPackages = vm.Provider.Files.Keys.Count(k =>
                k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                (k.Contains("/anim", StringComparison.OrdinalIgnoreCase) || AnimationCatalog.FinisherAnimation.IsMatch(k)));
            var packages = vm.Provider.Files.Keys.Count(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase));
            var maps = vm.Provider.Files.Keys.Count(k => k.EndsWith(".umap", StringComparison.OrdinalIgnoreCase));
            var summary = new
            {
                RegistryEntries = vm.AssetDataBuffers.Count,
                Packages = packages,
                MapPackages = maps,
                Characters = characters.Count,
                WeaponSkins = skins.Count,
                WeaponFamilies = families.Count,
                Charms = charms.Count,
                MapAssets = mapAssets.Count,
                MapWorlds = mapWorlds.Count,
                MapWorldPackages = mapWorldPackages,
                AnimationRegistrySequences = animRegistry,
                AnimationPackages = animPackages,
                PrimaryTypes = rows,
            };
            Directory.CreateDirectory(outDir);
            var inventoryPath = Path.Combine(outDir, "inventory.json");
            File.WriteAllText(inventoryPath, JsonConvert.SerializeObject(summary, Formatting.Indented));
            Console.WriteLine("INVENTORY registry=" + summary.RegistryEntries + " packages=" + summary.Packages + " maps=" + summary.MapPackages +
                              " characters=" + summary.Characters + " skins=" + summary.WeaponSkins + " families=" + summary.WeaponFamilies +
                              " charms=" + summary.Charms + " map_assets=" + summary.MapAssets + " map_worlds=" + summary.MapWorlds +
                              " map_world_packages=" + summary.MapWorldPackages + " anim_registry=" + summary.AnimationRegistrySequences +
                              " anim_packages=" + summary.AnimationPackages);
            Console.WriteLine("INVENTORY_WROTE " + inventoryPath);
            return 0;
        }

        if (args.Contains("tabaudit"))
        {
            var indexPath = Path.Combine(outDir, "animation-index.json");
            var index = AnimationIndex.TryLoadCurrent(indexPath, vm.Provider, MapExport.LastGameUpdate());
            var animationCatalog = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers, index?.Entries);
            var abilityModel = new System.Text.RegularExpressions.Regex(
                @"^ShooterGame/Content/Characters/[^_/][^/]*/S0/Ability_[^/]+/.*(Skelmesh|Staticmesh)\.uasset$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var abilityFiles = vm.Provider.Files.Keys.Count(path => abilityModel.IsMatch(path));
            var soundCount = 0;
            try { soundCount = GameSounds.List(vm.Provider).Count; }
            catch (Exception ex) { Console.WriteLine("TABAUDIT_SOUND_FAIL " + ex.Message); }
            var finisherCount = 0;
            try { finisherCount = FinisherExport.List(vm.Provider).Count; }
            catch (Exception ex) { Console.WriteLine("TABAUDIT_FINISHER_FAIL " + ex.Message); }
            var rows = new[]
            {
                new { Tab = "Agents", Count = AssetCatalog.Characters(vm.AssetDataBuffers).Count, Source = "CharacterDataAsset (normalized)" },
                new { Tab = "Weapon Skins", Count = AssetCatalog.WeaponSkins(vm.AssetDataBuffers).Count, Source = "EquippableSkinDataAsset (normalized)" },
                new { Tab = "Weapon Families", Count = AssetCatalog.WeaponFamilies(vm.AssetDataBuffers).Count, Source = "Guns/<category>/<gun>" },
                new { Tab = "Gun Buddies", Count = AssetCatalog.Charms(vm.AssetDataBuffers).Count, Source = "EquippableCharmDataAsset (normalized)" },
                new { Tab = "Flexes", Count = AssetCatalog.NormalizedPrimaryAssets(vm.AssetDataBuffers, "TotemDataAsset").Count, Source = "TotemDataAsset (normalized)" },
                new { Tab = "Abilities (model files)", Count = abilityFiles, Source = "AbilityModel.IsMatch" },
                new { Tab = "Animations (union catalog)", Count = animationCatalog.Count, Source = "AnimationCatalog.Build (registry + path + index)" },
                new { Tab = "Animations (class index)", Count = index?.Entries.Count ?? 0, Source = "AnimationIndex cache" },
                new { Tab = "Maps (.umap packages)", Count = vm.Provider.Files.Keys.Count(path => path.EndsWith(".umap", StringComparison.OrdinalIgnoreCase)), Source = "provider files" },
                new { Tab = "Map DataAssets", Count = AssetCatalog.MapAssets(vm.AssetDataBuffers).Count, Source = "MapDataAsset (normalized)" },
                new { Tab = "Sounds", Count = soundCount, Source = "GameSounds.List" },
                new { Tab = "Finishers (source folders)", Count = finisherCount, Source = "FinisherExport.List" },
            };
            var outputPath = Path.Combine(outDir, "tabaudit.json");
            File.WriteAllText(outputPath, JsonConvert.SerializeObject(new
            {
                Rows = rows,
                AnimationIndex = index?.Entries.Count ?? 0,
                AnimationPathCatalog = animationCatalog.Count,
                Note = "Counts are source catalogs, not proof that every UI row loaded; the UI applies model/effect filters.",
            }, Formatting.Indented));
            foreach (var row in rows) Console.WriteLine("TABAUDIT " + row.Tab + " " + row.Count + " | " + row.Source);
            Console.WriteLine("TABAUDIT_WROTE " + outputPath);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("census"))
        {
            var rawTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var buffer in vm.AssetDataBuffers)
            {
                if (buffer?.TagsAndValues == null) continue;
                foreach (var tag in buffer.TagsAndValues)
                {
                    if (tag.Key.PlainText != "PrimaryAssetType") continue;
                    rawTypes[tag.Value] = rawTypes.GetValueOrDefault(tag.Value) + 1;
                }
            }
            var wanted = new[] { "CharacterDataAsset", "EquippableSkinDataAsset", "EquippableCharmDataAsset" };
            var dump = wanted.ToDictionary(type => type,
                type => AssetCatalog.NormalizedPrimaryAssets(vm.AssetDataBuffers, type));
            foreach (var type in wanted)
                Console.WriteLine("CENSUS " + type + " raw=" + rawTypes.GetValueOrDefault(type) + " unique=" + dump[type].Count);
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "census.json"), JsonConvert.SerializeObject(dump, Formatting.Indented));
            Console.WriteLine("CENSUS_WROTE " + Path.Combine(outDir, "census.json"));

            var skinPaths = dump["EquippableSkinDataAsset"];
            var familyByPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var family in AssetCatalog.WeaponFamilies(vm.AssetDataBuffers))
                foreach (var familySkinPath in family.Skins)
                    familyByPath[familySkinPath] = family.Key;
            var stats = new List<string>();
            var familyCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var skinPath in skinPaths)
            {
                try
                {
                    var cls = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(skinPath + "_C");
                    var cdo = cls?.ClassDefaultObject.Load();
                    if (cdo == null) { stats.Add(skinPath + "|ERROR|0|0|CDO null"); continue; }
                    var levels = cdo.GetOrDefault("Levels", Array.Empty<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>());
                    var chromas = cdo.GetOrDefault("Chromas", Array.Empty<UObject>());
                    var family = familyByPath.GetValueOrDefault(skinPath, "unknown");
                    familyCounts[family] = familyCounts.GetValueOrDefault(family) + 1;
                    stats.Add(skinPath + "|" + family + "|" + levels.Length + "|" + chromas.Length);
                }
                catch (Exception ex)
                {
                    stats.Add(skinPath + "|ERROR|0|0|" + ex.Message);
                }
            }
            File.WriteAllLines(Path.Combine(outDir, "skins.tsv"), stats);
            Console.WriteLine("SKINS_LOADED " + stats.Count);
            foreach (var (family, count) in familyCounts.OrderByDescending(f => f.Value))
                Console.WriteLine("SKIN_FAMILY " + family + " " + count);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("coverage"))
        {
            var terms = Environment.GetCommandLineArgs().SkipWhile(a => a != "coverage").Skip(1).ToList();
            var root = terms.FirstOrDefault() ?? Path.Combine(outDir, "Exports");
            var filter = terms.Skip(1).FirstOrDefault() ?? "";
            if (!Directory.Exists(root))
            {
                Console.WriteLine("COVERAGE_ROOT_MISSING " + root);
                return 2;
            }

            var manifestPaths = Directory.EnumerateFiles(root, "*.manifest.json", SearchOption.AllDirectories)
                .Where(path => string.IsNullOrEmpty(filter) || path.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var rows = new List<object>();
            var failures = new List<string>();
            var destinations = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var assetTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int parts = 0, materials = 0, textures = 0, clips = 0, steps = 0, sources = 0, sounds = 0, effects = 0;
            int mapActors = 0, mapInstances = 0, collisionMeshes = 0, collisionElements = 0;
            int missing = 0, unsupported = 0, files = 0, unresolved = 0;
            foreach (var manifestPath in manifestPaths)
            {
                try
                {
                    var manifest = JsonConvert.DeserializeObject<ExportManifest>(File.ReadAllText(manifestPath));
                    if (manifest == null) { failures.Add(manifestPath + "|null"); continue; }
                    var manifestParts = manifest.Parts ?? new List<ExportManifest.ManifestPart>();
                    var manifestMaterials = manifestParts.SelectMany(part => part.Materials ?? new()).ToList();
                    var manifestTextures = manifestMaterials.SelectMany(material => material.Textures ?? new()).ToList();
                    var manifestFiles = manifest.Files ?? new Dictionary<string, List<string>>();
                    var missingFiles = 0;
                    foreach (var file in manifestFiles.Values.SelectMany(list => list ?? new()))
                    {
                        files++;
                        var full = Path.IsPathRooted(file)
                            ? file
                            : Path.Combine(Path.GetDirectoryName(manifestPath)!, file);
                        if (!File.Exists(full)) { unresolved++; missingFiles++; }
                    }

                    parts += manifestParts.Count;
                    materials += manifestMaterials.Count;
                    textures += manifestTextures.Count;
                    clips += manifest.AnimationClips?.Count ?? 0;
                    steps += manifest.AnimationSteps?.Count ?? 0;
                    sources += manifest.AnimationSources?.Count ?? 0;
                    sounds += manifest.Sounds?.Count ?? 0;
                    effects += manifest.Effects?.Count ?? 0;
                    missing += manifest.Missing?.Count ?? 0;
                    unsupported += manifest.Unsupported?.Count ?? 0;
                    if (manifest.Map is { } map)
                    {
                        mapActors += map.Actors?.Count ?? 0;
                        mapInstances += map.InstanceCount;
                    }
                    collisionMeshes += manifestParts.Where(part => part.Collision is { Count: > 0 })
                        .Select(part => part.SourceMeshPath).Where(path => !string.IsNullOrWhiteSpace(path))
                        .Distinct(StringComparer.OrdinalIgnoreCase).Count();
                    collisionElements += manifestParts.Sum(part => part.Collision?.Count ?? 0);
                    destinations[manifest.Destination ?? ""] = destinations.GetValueOrDefault(manifest.Destination ?? "") + 1;
                    assetTypes[manifest.AssetType ?? ""] = assetTypes.GetValueOrDefault(manifest.AssetType ?? "") + 1;
                    rows.Add(new
                    {
                        manifest.Name,
                        manifest.Destination,
                        manifest.AssetType,
                        manifest.SourceAsset,
                        Parts = manifestParts.Count,
                        Materials = manifestMaterials.Count,
                        Textures = manifestTextures.Count,
                        Clips = manifest.AnimationClips?.Count ?? 0,
                        Sounds = manifest.Sounds?.Count ?? 0,
                        Effects = manifest.Effects?.Count ?? 0,
                        Missing = manifest.Missing?.Count ?? 0,
                        Unsupported = manifest.Unsupported?.Count ?? 0,
                        Files = manifestFiles.Values.Sum(list => list?.Count ?? 0),
                        MissingFiles = missingFiles,
                        ManifestPath = manifestPath,
                    });
                }
                catch (Exception ex)
                {
                    failures.Add(manifestPath + "|" + ex.Message);
                }
            }

            var summary = new
            {
                Root = root,
                Filter = filter,
                Manifests = manifestPaths.Count,
                Parsed = rows.Count,
                Failed = failures.Count,
                Destinations = destinations,
                AssetTypes = assetTypes,
                Parts = parts,
                Materials = materials,
                Textures = textures,
                AnimationClips = clips,
                AnimationSteps = steps,
                AnimationSources = sources,
                Sounds = sounds,
                Effects = effects,
                MapActors = mapActors,
                MapInstances = mapInstances,
                CollisionMeshes = collisionMeshes,
                CollisionElements = collisionElements,
                Missing = missing,
                Unsupported = unsupported,
                Files = files,
                UnresolvedFiles = unresolved,
                Failures = failures.Take(40).ToList(),
            };
            Directory.CreateDirectory(outDir);
            var coveragePath = Path.Combine(outDir, "coverage.json");
            File.WriteAllText(coveragePath, JsonConvert.SerializeObject(new { Summary = summary, Exports = rows }, Formatting.Indented));
            Console.WriteLine("COVERAGE " + JsonConvert.SerializeObject(summary));
            Console.WriteLine("COVERAGE_WROTE " + coveragePath);
            return failures.Count == 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("sequenceexport"))
        {
            static string Normalize(string path) => path.Replace("/Game/", "ShooterGame/Content/");
            var package = "ShooterGame/Content/Characters/Wushu/S0/CharSelect/Anims/CS_Wushu_S0_CharSelect_Montage";
            var name = package[(package.LastIndexOf('/') + 1)..];
            var montageItem = new AnimationItem(package, name);
            var montage = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.Animation.UAnimMontage>(package + "." + name);
            if (montage == null) { Console.WriteLine("SEQUENCE_MISSING " + package); return 2; }
            var clips = new List<AnimationItem>();
            foreach (var clipPath in montage.SlotAnimTracks.SelectMany(t => t.AnimTrack?.AnimSegments ?? [])
                         .Select(s => s.AnimReference?.ResolvedObject?.GetPathName()).Where(p => p != null))
            {
                var normalized = Normalize(clipPath!);
                var dot = normalized.LastIndexOf('.');
                if (dot <= 0) continue;
                clips.Add(new AnimationItem(normalized[..dot], normalized[(dot + 1)..]));
            }
            var paths = new List<string>();
            foreach (var clip in clips.DistinctBy(c => c.ObjectPath))
            {
                var psa = await ValorantPorting.Export.AnimationExport.ExportPsa(clip);
                Console.WriteLine("SEQUENCE_PSA " + clip.Name + " " + (psa ?? "null"));
                if (psa == null) return 3;
                paths.Add(psa);
            }
            var baseScene = Path.Combine(outDir, "matrix", "Jett_VandalGold_anim_tp.json");
            var root = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(baseScene));
            var steps = (Newtonsoft.Json.Linq.JArray)root["Data"]!["Steps"]!;
            var kept = new Newtonsoft.Json.Linq.JArray();
            foreach (var step in steps)
            {
                var type = step["Data"]?["Type"]?.ToString();
                if (type is "Character" or "Weapon") kept.Add(step.DeepClone());
            }
            var sequenceName = "Wushu CharSelect Sequence";
            kept.Add(Newtonsoft.Json.Linq.JObject.FromObject(new Dictionary<string, object?>
            {
                ["AssetsRoot"] = App.AssetsFolder.FullName,
                ["Data"] = new Dictionary<string, object?>
                {
                    ["Name"] = sequenceName,
                    ["Type"] = "Animation",
                    ["AnimationPath"] = paths[0],
                    ["SequencePaths"] = paths,
                    ["Repeat"] = 1,
                    ["Mode"] = "Replace",
                },
                ["Settings"] = new Dictionary<string, object?> { ["SceneTarget"] = "agent:TP" },
            }));
            root["Data"]!["Name"] = sequenceName;
            root["Data"]!["Steps"] = kept;
            var scenePath = Path.Combine(outDir, "matrix", "Sequence_Wushu_CharSelect_tp.json");
            File.WriteAllText(scenePath, root.ToString(Newtonsoft.Json.Formatting.Indented));
            Console.WriteLine("SEQUENCE_SCENE " + scenePath);
            return 0;
        }

        if (args.Contains("animset"))
        {
            var terms = args.SkipWhile(a => a != "animset").Skip(1).ToList();
            if (terms.Count < 2)
            {
                Console.WriteLine("ANIMSET needs <agent> <weapon> [skin] [maxActions]");
                return 1;
            }
            var agent = terms[0];
            var weapon = terms[1];
            var skin = terms.Count > 2 ? terms[2] : "";
            if (skin is "-" or "none" or "base") skin = "";
            var maxActions = terms.Count > 3 && int.TryParse(terms[3], out var parsedActions) ? parsedActions : 12;

            static bool HasAction(string name, string action) =>
                name.Split('_').Any(part => part.Equals(action, StringComparison.OrdinalIgnoreCase));
            static bool MatchesWeapon(AnimationItem item, string weapon) =>
                item.Name.Contains("_" + weapon + "_", StringComparison.OrdinalIgnoreCase) ||
                item.ObjectPath.Contains("/" + weapon + "/", StringComparison.OrdinalIgnoreCase);
            var all = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers)
                .Where(item => item.Kind == EAnimationKind.Single)
                .ToList();
            var agentItems = all.Where(item =>
                    item.ObjectPath.Contains("/Characters/" + agent + "/", StringComparison.OrdinalIgnoreCase) ||
                    item.Name.Contains("_" + agent + "_", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var coreItems = all.Where(item =>
                    item.ObjectPath.Contains("/Characters/_Core/", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var weaponItems = all.Where(item =>
                    item.ObjectPath.Contains("/Equippables/Guns/", StringComparison.OrdinalIgnoreCase) &&
                    (item.ObjectPath.Contains("/" + weapon + "/", StringComparison.OrdinalIgnoreCase) ||
                     item.Name.Contains("_" + weapon + "_", StringComparison.OrdinalIgnoreCase)))
                .ToList();
            var baseWeaponItems = weaponItems.Where(item =>
                    item.ObjectPath.Contains("/S0/", StringComparison.OrdinalIgnoreCase) ||
                    item.Name.Contains("_S0_", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (!string.IsNullOrEmpty(skin))
                weaponItems = weaponItems.Where(item =>
                        item.ObjectPath.Contains("/" + skin + "/", StringComparison.OrdinalIgnoreCase) ||
                        item.Name.Contains("_" + skin + "_", StringComparison.OrdinalIgnoreCase))
                    .Concat(baseWeaponItems)
                    .DistinctBy(item => item.ObjectPath)
                    .ToList();
            else if (baseWeaponItems.Count > 0)
                weaponItems = baseWeaponItems;

            static int ArmRank(AnimationItem item, string agent, string skin)
            {
                var rank = item.Name.Length;
                if (!string.IsNullOrEmpty(skin) &&
                    (item.ObjectPath.Contains("/" + skin + "/", StringComparison.OrdinalIgnoreCase) ||
                     item.Name.Contains("_" + skin + "_", StringComparison.OrdinalIgnoreCase)))
                    rank -= 2000;
                if (item.Name.Contains("_Core_", StringComparison.OrdinalIgnoreCase)) rank -= 1000;
                if (item.ObjectPath.Contains("/Ability_", StringComparison.OrdinalIgnoreCase)) rank += 500;
                if (item.ObjectPath.Contains("/Characters/" + agent + "/", StringComparison.OrdinalIgnoreCase)) rank -= 10;
                return rank;
            }

            var actions = new[]
            {
                "EquipFast", "Equip", "ReloadEmpty", "Reload", "FireZoomed", "FireAdd", "Fire",
                "InspectLoop", "InspectIn", "Inspect", "IdlePose", "Idle", "GunDown"
            };
            var psaCache = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            async Task<string?> Psa(AnimationItem? item)
            {
                if (item is null) return null;
                if (psaCache.TryGetValue(item.ObjectPath, out var cached)) return cached;
                var path = await AnimationExport.ExportPsa(item);
                psaCache[item.ObjectPath] = path;
                return path;
            }

            var rows = new List<object>();
            foreach (var action in actions.Take(maxActions))
            {
                var arm = agentItems.Concat(coreItems).Concat(weaponItems)
                    .Where(item => item.Name.StartsWith("FP_", StringComparison.OrdinalIgnoreCase) &&
                                   MatchesWeapon(item, weapon) && HasAction(item.Name, action))
                    .OrderBy(item => ArmRank(item, agent, skin))
                    .ThenBy(item => item.Name.Length)
                    .FirstOrDefault();
                var tp = agentItems.Concat(coreItems).Concat(weaponItems)
                    .Where(item => item.Name.StartsWith("TP_", StringComparison.OrdinalIgnoreCase) &&
                                   MatchesWeapon(item, weapon) && HasAction(item.Name, action))
                    .OrderBy(item => ArmRank(item, agent, skin))
                    .ThenBy(item => item.Name.Length)
                    .ToList();
                var upper = tp.FirstOrDefault(item => item.Name.EndsWith("_UB", StringComparison.OrdinalIgnoreCase));
                var lower = tp.FirstOrDefault(item => item.Name.EndsWith("_LB", StringComparison.OrdinalIgnoreCase));
                var full = tp.FirstOrDefault(item => !item.Name.EndsWith("_UB", StringComparison.OrdinalIgnoreCase) &&
                                                     !item.Name.EndsWith("_LB", StringComparison.OrdinalIgnoreCase));
                var gunFp = arm is null ? null : AnimationPairs.GunClipFor(arm, weaponItems)
                    ?? weaponItems.FirstOrDefault(item => item.Name.StartsWith("GN_", StringComparison.OrdinalIgnoreCase) && HasAction(item.Name, action));
                var gunTp = upper is null && lower is null && full is null ? null :
                    AnimationPairs.GunClipFor(upper ?? lower ?? full!, weaponItems)
                    ?? weaponItems.FirstOrDefault(item => item.Name.StartsWith("GNTP_", StringComparison.OrdinalIgnoreCase) && HasAction(item.Name, action));

                var fpPsa = await Psa(arm);
                var upperPsa = await Psa(upper ?? full);
                var lowerPsa = await Psa(lower);
                var gunFpPsa = await Psa(gunFp);
                var gunTpPsa = await Psa(gunTp);
                if (fpPsa is null && upperPsa is null && lowerPsa is null && gunFpPsa is null && gunTpPsa is null) continue;
                rows.Add(new
                {
                    Action = action,
                    FP = arm?.Name,
                    FPPsa = fpPsa,
                    TPUpper = (upper ?? full)?.Name,
                    TPUpperPsa = upperPsa,
                    TPLower = lower?.Name,
                    TPLowerPsa = lowerPsa,
                    GunFP = gunFp?.Name,
                    GunFPPsa = gunFpPsa,
                    GunTP = gunTp?.Name,
                    GunTPPsa = gunTpPsa,
                });
            }

            var bundle = new
            {
                Name = ExportManifest.SafeName(agent + "_" + weapon + (string.IsNullOrEmpty(skin) ? "" : "_" + skin) + "_AnimSet"),
                Agent = agent,
                Weapon = weapon,
                Skin = skin,
                GeneratedUtc = DateTime.UtcNow.ToString("O"),
                Actions = rows,
            };
            Directory.CreateDirectory(outDir);
            var bundlePath = Path.Combine(outDir, "animset-" + bundle.Name + ".json");
            File.WriteAllText(bundlePath, JsonConvert.SerializeObject(bundle, Formatting.Indented));
            Console.WriteLine("ANIMSET agent=" + agent + " weapon=" + weapon + " skin=" + (string.IsNullOrEmpty(skin) ? "-" : skin) +
                              " actions=" + rows.Count + " psas=" + psaCache.Values.Count(path => path != null) + " wrote=" + bundlePath);

            // A multi-action Blender scene: keep the base scene's agent/weapon model steps and replace its single
            // animation with one step per synchronized FP/TP action. This is the research prototype for the unified
            // project workflow; the add-on imports each step as an Action.
            var baseScenePath = Path.Combine(outDir, "matrix", "Agent30_" + agent + "_anim_fp.json");
            if (!File.Exists(baseScenePath))
                baseScenePath = Path.Combine(Path.GetTempPath(), "opencode", "gold-export", "matrix",
                    "Agent30_" + agent + "_anim_fp.json");
            if (File.Exists(baseScenePath))
            {
                var baseScene = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(baseScenePath));
                if (baseScene["Data"]?["Steps"] is Newtonsoft.Json.Linq.JArray baseSteps)
                {
                    var kept = new Newtonsoft.Json.Linq.JArray();
                    foreach (var step in baseSteps)
                    {
                        var type = step["Data"]?["Type"]?.ToString();
                        if (type is "Character" or "Weapon") kept.Add(step.DeepClone());
                    }
                    foreach (var rowObject in rows)
                    {
                        var row = Newtonsoft.Json.Linq.JObject.FromObject(rowObject);
                        string? Value(string name) => row[name]?.ToString();
                        void AddStep(string target, string? lower, string? upper, string? gun)
                        {
                            if (string.IsNullOrEmpty(lower) && string.IsNullOrEmpty(upper))
                            {
                                if (string.IsNullOrEmpty(gun)) return;
                                target = "gun";
                                lower = gun;
                                gun = null;
                            }
                            var data = new Newtonsoft.Json.Linq.JObject
                            {
                                ["Name"] = Value("Action") + " " + target,
                                ["Type"] = "Animation",
                                ["AnimationPath"] = lower ?? upper ?? "",
                                ["Repeat"] = 1,
                                ["Mode"] = "Replace",
                            };
                            if (!string.IsNullOrEmpty(upper) && !string.IsNullOrEmpty(lower))
                                data["UpperAnimationPath"] = upper;
                            if (!string.IsNullOrEmpty(gun)) data["GunAnimationPath"] = gun;
                            kept.Add(new Newtonsoft.Json.Linq.JObject
                            {
                                ["SceneTarget"] = target,
                                ["Data"] = data,
                                ["Settings"] = new Newtonsoft.Json.Linq.JObject { ["SceneTarget"] = target },
                            });
                        }
                        AddStep("agent:FP", Value("FPPsa"), null, Value("GunFPPsa"));
                        AddStep("agent:TP", Value("TPLowerPsa"), Value("TPUpperPsa"), Value("GunTPPsa"));
                    }
                    baseScene["Data"]!["Steps"] = kept;
                    baseScene["Data"]!["Name"] = bundle.Name + " Scene";
                    var scenePath = Path.Combine(outDir, "animset-" + bundle.Name + "-scene.json");
                    File.WriteAllText(scenePath, baseScene.ToString(Formatting.Indented));
                    Console.WriteLine("ANIMSET_SCENE " + scenePath);
                }
            }
            return rows.Count > 0 ? 0 : 1;
        }

        if (args.Contains("abilityrelations"))
        {
            var terms = args.SkipWhile(a => a != "abilityrelations").Skip(1).ToList();
            var abilityPath = terms.FirstOrDefault() ??
                       "/Game/Characters/Wushu/S0/Ability_E/AbilityPrimaryAsset_Wushu_E";
            var result = AnimationRelationships.ForAbility(vm.Provider, abilityPath);
            Console.WriteLine($"ABILITYRELATIONS owner={abilityPath} slots={result?.Entries.Count ?? 0} " +
                              $"summary={result?.Summary ?? "none"}");
            foreach (var entry in result?.Entries.Take(8) ?? Enumerable.Empty<AnimationRelationships.Entry>())
                Console.WriteLine($"  ABILITY_SLOT {entry.Map}/{entry.Slot} -> {entry.ObjectPath}");
            return result != null ? 0 : 1;
        }

        if (args.Contains("abilitycatalog"))
        {
            var catalog = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers);
            var roots = AbilityCatalog.Build(vm.Provider, catalog);
            var objects = roots.Sum(root => root.PrimaryObjects);
            var modelRoots = roots.Count(root => root.HasModel);
            var slots = roots.Sum(root => root.MapSlots);
            var variantSlots = roots.Sum(root => root.VariantMapSlots);
            var rowSlots = roots.Sum(root => root.RowSlots);
            var rawRowSlots = roots.Sum(root => root.RawRowSlots);
            var targetPaths = roots.SelectMany(root => root.MapSlotTargets)
                .Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var anims = roots.SelectMany(root => root.AnimationPaths).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            Console.WriteLine($"ABILITYCATALOG roots={roots.Count} objects={objects} modelRoots={modelRoots} " +
                              $"effectOnly={roots.Count - modelRoots} slots={variantSlots} representativeSlots={slots} " +
                              $"rowSlots={rowSlots} rawRowSlots={rawRowSlots} targetPaths={targetPaths} animations={anims} " +
                              $"named={roots.Count(root => !string.IsNullOrEmpty(root.Name))} " +
                              $"described={roots.Count(root => !string.IsNullOrEmpty(root.Description))} " +
                              $"withMaps={roots.Count(root => root.MapCounts.Count > 0)}");
            foreach (var root in roots.Where(root => root.HasModel).Take(8))
                Console.WriteLine($"ABILITYCATALOG_ROOT {root.Agent}|{root.Key}|{root.Name}|models={root.ModelFiles}|slots={root.MapSlots}|anims={root.AnimationCount}");
            foreach (var root in roots.OrderByDescending(root => root.VariantMapSlots).Take(6))
                Console.WriteLine($"ABILITYCATALOG_TOP {root.Agent}|{root.Key}|{root.Name}|representative={root.MapSlots}|rootSlots={root.VariantMapSlots}|rawRows={root.RawRowSlots}|targets={root.TargetSlots}");
            return roots.Count > 0 ? 0 : 1;
        }

        if (args.Contains("agentcatalog"))
        {
            var characters = AssetCatalog.Characters(vm.AssetDataBuffers);
            var agents = AgentCatalog.BuildAll(vm.Provider, characters);
            var abilities = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers);
            var roots = AbilityCatalog.Build(vm.Provider, abilities);
            AgentCatalog.JoinModels(agents, roots);
            Console.WriteLine($"AGENTCATALOG agents={agents.Count} abilities={agents.Sum(agent => agent.Abilities.Count)} " +
                              $"with4={agents.Count(agent => agent.Abilities.Count == 4)} " +
                              $"with5={agents.Count(agent => agent.Abilities.Count == 5)} " +
                              $"other={agents.Count(agent => agent.Abilities.Count is not (4 or 5))} " +
                              $"starting6={agents.Count(agent => agent.StartingEquippables.Count == 6)} " +
                              $"starting7={agents.Count(agent => agent.StartingEquippables.Count == 7)} " +
                              $"starting8={agents.Count(agent => agent.StartingEquippables.Count == 8)} " +
                              $"named={agents.Count(agent => !string.IsNullOrEmpty(agent.Name))} " +
                              $"described={agents.Count(agent => !string.IsNullOrEmpty(agent.Description))} " +
                              $"roles={agents.Count(agent => !string.IsNullOrEmpty(agent.Role))} " +
                              $"tags={agents.Count(agent => agent.Tags.Count > 0)} " +
                              $"uuids={agents.Count(agent => !string.IsNullOrEmpty(agent.Uuid))} " +
                              $"effectOnlyAgents={agents.Count(agent => agent.HasNoModelRoots)}");
            foreach (var agent in agents)
            {
                Console.WriteLine($"AGENT {agent.Codename}|{agent.Name}|{agent.RoleName}|" +
                                  $"abilities={string.Join(",", agent.Abilities.Select(a => a.Key + ":" + a.Name))}|" +
                                  $"starting={agent.StartingEquippables.Count}|modelRoots={agent.ModelRoots}|" +
                                  $"effectOnlyRoots={agent.EffectOnlyRoots}|tags={string.Join(",", agent.Tags)}");
            }
            return agents.Count == 30 ? 0 : 1;
        }

        if (args.Contains("weapondetail"))
        {
            var terms = args.SkipWhile(a => a != "weapondetail").Skip(1).ToList();
            var skinPath = terms.FirstOrDefault() ?? "/Game/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset";
            var detail = WeaponDetailCatalog.Build(vm.Provider, skinPath);
            if (detail == null) { Console.WriteLine("WEAPONDETAIL_NONE " + skinPath); return 1; }
            Console.WriteLine($"WEAPONDETAIL skin={detail.Name} levels={detail.Levels.Count} chromas={detail.Chromas.Count} " +
                              $"theme={detail.Theme} tier={detail.Tier} wallpaper={detail.Wallpaper} uuid={detail.Uuid} " +
                              $"defaultChroma={detail.DefaultChroma}");
            foreach (var level in detail.Levels)
                Console.WriteLine($"WEAPONLEVEL {level.Index + 1} {level.Path} | bullet={level.BulletMesh} | " +
                                  $"bulletMat={level.BulletMaterial} | shell1P={level.ShellCasing1P} | shell3P={level.ShellCasing3P} | " +
                                  $"buddy={level.BuddyMount} | effects={level.EffectOverrides.Count} | video={level.Video} | " +
                                  $"viewer={level.ModelViewerFxc} | uuid={level.Uuid}");
            foreach (var chroma in detail.Chromas)
                Console.WriteLine($"WEAPONCHROMA {chroma.Index + 1} {chroma.Path} | attachments={chroma.AttachmentOverrides.Count} | " +
                                  $"video={chroma.Video} | viewer={chroma.ModelViewerFxc} | uuid={chroma.Uuid}");
            Console.WriteLine("WEAPONDETAIL_DESCRIBE");
            Console.WriteLine(WeaponDetailCatalog.Describe(detail.Levels.FirstOrDefault(),
                detail.Chromas.FirstOrDefault()));
            return 0;
        }

        if (args.Contains("weaponoverridecensus"))
        {
            var skins = AssetCatalog.WeaponSkins(vm.AssetDataBuffers);
            int levels = 0, chromas = 0, bullet = 0, shell = 0, buddy = 0, effects = 0, viewer = 0, videos = 0,
                chromaAttachments = 0, skinAttachments = 0, levelAttachmentSkins = 0, failed = 0;
            int levelViewer = 0, chromaViewer = 0, levelVideos = 0, chromaVideos = 0;
            int directSkinAttachments = 0, anyChromaAttachmentSkins = 0, skinOrChromaAttachments = 0;
            foreach (var skin in skins)
            {
                var detail = WeaponDetailCatalog.Build(vm.Provider, skin);
                if (detail == null) { failed++; continue; }
                levels += detail.Levels.Count;
                chromas += detail.Chromas.Count;
                if (detail.HasLevelAttachmentOverrides) levelAttachmentSkins++;
                if (detail.HasSkinAttachmentOverrides) skinAttachments++;
                if (detail.HasDirectSkinAttachmentOverrides) directSkinAttachments++;
                if (detail.Chromas.Any(chroma => chroma.AttachmentOverrides.Count > 0)) anyChromaAttachmentSkins++;
                if (detail.HasSkinAttachmentOverrides ||
                    detail.Chromas.Any(chroma => chroma.AttachmentOverrides.Count > 0)) skinOrChromaAttachments++;
                foreach (var level in detail.Levels)
                {
                    if (level.BulletMesh.Length > 0) bullet++;
                    if (level.ShellCasing1P.Length > 0) shell++;
                    if (level.BuddyMount.Length > 0) buddy++;
                    if (level.EffectOverrides.Count > 0) effects++;
                    if (level.ModelViewerFxc.Length > 0) { viewer++; levelViewer++; }
                    if (level.Video.Length > 0) { videos++; levelVideos++; }
                }
                foreach (var chroma in detail.Chromas)
                {
                    if (chroma.AttachmentOverrides.Count > 0) chromaAttachments++;
                    if (chroma.ModelViewerFxc.Length > 0) { viewer++; chromaViewer++; }
                    if (chroma.Video.Length > 0) { videos++; chromaVideos++; }
                }
            }
            Console.WriteLine($"WEAPONOVERRIDES skins={skins.Count} levels={levels} chromas={chromas} " +
                              $"bullet={bullet} shell={shell} buddy={buddy} effects={effects} " +
                              $"viewer={viewer} (levels={levelViewer} chromas={chromaViewer}) " +
                              $"videos={videos} (levels={levelVideos} chromas={chromaVideos}) " +
                              $"chromaAttachments={chromaAttachments} skinAttachments={skinAttachments} " +
                              $"directSkinAttachments={directSkinAttachments} anyChromaAttachmentSkins={anyChromaAttachmentSkins} " +
                              $"skinOrChromaAttachments={skinOrChromaAttachments} " +
                              $"levelAttachmentSkins={levelAttachmentSkins} failed={failed}");
            return failed == 0 ? 0 : 1;
        }

        if (args.Contains("weaponmanifest"))
        {
            const string skinPath = "/Game/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset.AK_Hellfire_PrimaryAsset_C";
            const string chromaPath = "/Game/Equippables/Guns/Rifles/AK/Hellfire/Chromas/v1/AK_Hellfire_v1_PrimaryAsset.AK_Hellfire_v1_PrimaryAsset_C";
            var skin = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(skinPath)?.ClassDefaultObject.Load();
            var chroma = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(chromaPath);
            if (skin == null || chroma == null) { Console.WriteLine("WEAPONMANIFEST_NONE"); return 1; }
            var weaponData = await ExportData.Create(skin, EAssetType.Weapon, chroma, new ExportChoices(0), skin);
            var manifest = ExportManifest.From(weaponData, "blender", skinPath);
            Console.WriteLine($"WEAPONMANIFEST level={manifest.SelectedWeaponLevel} " +
                              $"chroma={manifest.SelectedWeaponChroma} parts={manifest.Parts.Count} " +
                              $"materials={manifest.Parts.Sum(part => part.Materials.Count)}");
            return manifest.SelectedWeaponLevel == 0 &&
                   manifest.SelectedWeaponChroma.Contains("AK_Hellfire_v1", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
        }

        if (args.Contains("attachmentcatalog"))
        {
            var paths = AssetCatalog.Attachments(vm.AssetDataBuffers);
            var attachments = AttachmentCatalog.Build(vm.Provider, paths);
            var familyKeys = vm.Provider.Files.Keys
                .Where(key => key.Contains("/Equippables/Guns/Attachments/", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var familyPackages = familyKeys.Count(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase));
            Console.WriteLine($"ATTACHMENTCATALOG registry={paths.Count} rows={attachments.Count} " +
                              $"sockets={attachments.Count(a => a.Socket.Length > 0)} " +
                              $"bases={attachments.Count(a => a.Base.Length > 0)} " +
                              $"uuids={attachments.Count(a => a.Uuid.Length > 0)} " +
                              $"meshes={attachments.Count(a => a.Mesh1P.Length > 0 || a.Mesh3P.Length > 0)} " +
                              $"animations={attachments.Sum(a => a.Animations)} " +
                              $"particles={attachments.Sum(a => a.Particles)} " +
                              $"packages={attachments.Sum(a => a.Packages)} " +
                              $"familyPackages={familyPackages} familyFiles={familyKeys.Count} " +
                              $"duplicates={attachments.Count - attachments.Select(a => a.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()}");
            foreach (var attachment in attachments)
                Console.WriteLine($"ATTACHMENT {attachment.Socket}|{attachment.Gun}|{attachment.Name}|" +
                                  $"base={attachment.Base}|1p={attachment.Mesh1P}|3p={attachment.Mesh3P}|" +
                                  $"anims={attachment.Animations}|fx={attachment.Particles}|models={attachment.Models}|" +
                                  $"packages={attachment.Packages}|uuid={attachment.Uuid}");
            return attachments.Count > 0 ? 0 : 1;
        }

        if (args.Contains("buddyflexcatalog"))
        {
            var buddyPaths = AssetCatalog.Buddies(vm.AssetDataBuffers);
            var flexPaths = AssetCatalog.Flexes(vm.AssetDataBuffers);
            var buddies = CollectibleCatalog.BuildBuddies(vm.Provider, buddyPaths);
            var flexes = CollectibleCatalog.BuildFlexes(vm.Provider, flexPaths);
            Console.WriteLine($"BUDDYFLEXCATALOG buddies={buddies.Count} buddyAnims={buddies.Count(b => b.Animation.Length > 0)} " +
                              $"buddyIdleFx={buddies.Count(b => b.IdleFx.Length > 0)} " +
                              $"buddyFireFx={buddies.Count(b => b.FireFx.Length > 0)} " +
                              $"buddyUuids={buddies.Count(b => b.Uuid.Length > 0)} " +
                              $"flexes={flexes.Count} flexMaps={flexes.Count(f => f.Maps.Count > 0)} " +
                              $"flexSlots={flexes.Sum(f => f.MapSlots.Count)} " +
                              $"flexAnims={flexes.Sum(f => f.FolderAnimations)} " +
                              $"flexInspectFx={flexes.Count(f => f.InspectFx.Length > 0)} " +
                              $"flexInspectFxAssets={flexes.Where(f => f.InspectFx.Length > 0).Select(f => f.InspectFx).Distinct(StringComparer.OrdinalIgnoreCase).Count()} " +
                              $"flexViewerFx={flexes.Count(f => f.ViewerFx.Length > 0)}");
            var afterglow = buddies.FirstOrDefault(b => b.Name.Contains("Afterglow", StringComparison.OrdinalIgnoreCase));
            if (afterglow != null)
                Console.WriteLine($"BUDDY Afterglow|{afterglow.Name}|{CollectibleCatalog.Describe(afterglow)}|charm={afterglow.Charm}");
            var airhorn = flexes.FirstOrDefault(f => f.Name.Contains("Airhorn", StringComparison.OrdinalIgnoreCase));
            if (airhorn != null)
                Console.WriteLine($"FLEX Airhorn|{airhorn.Name}|{CollectibleCatalog.Describe(airhorn)}|totem={airhorn.Totem}");
            foreach (var flex in flexes.Where(f => f.Maps.Count > 0))
                Console.WriteLine($"FLEX_MAPS {flex.Name}|maps={string.Join(",", flex.Maps.Select(p => p.Key + ":" + p.Value))}|" +
                                  $"slots={flex.MapSlots.Count}|anims={flex.FolderAnimations}|inspect={flex.InspectFx}|viewer={flex.ViewerFx}");
            return buddies.Count > 0 && flexes.Count > 0 ? 0 : 1;
        }

        if (args.Contains("buddyscene"))
        {
            var buddyPath = args.SkipWhile(a => a != "buddyscene").Skip(1).FirstOrDefault()
                ?? "/Game/Equippables/Buddies/Afterglow/GunBuddy_Afterglow_PrimaryAsset";
            var buddyEntry = CollectibleCatalog.BuildBuddy(vm.Provider, buddyPath);
            var buddyLevelPath = buddyEntry?.Level ?? buddyPath;
            var buddyAsset = CollectibleCatalog.LoadAsset(vm.Provider, buddyLevelPath);
            if (buddyAsset == null) { Console.WriteLine("BUDDYSCENE_NONE " + buddyLevelPath); return 1; }
            var buddyData = await ExportData.Create(buddyAsset, EAssetType.GunBuddy, buddyAsset, new ExportChoices(), buddyAsset);
            buddyData.Name = "Afterglow Buddy";
            if (buddyEntry != null)
                buddyData.Collectible = new ExportData.CollectibleInfo
                {
                    Animation = buddyEntry.Animation,
                    IdleFx = buddyEntry.IdleFx,
                    FireFx = buddyEntry.FireFx,
                };
            var buddyStep = BlenderService.ExportMessage(buddyData, new BlenderExportSettings
            {
                ReorientBones = true,
                SceneRole = "ability",
                SceneTarget = null,
            });
            var psaPath = Path.Combine(outDir, "Assets",
                "ShooterGame/Content/Equippables/Buddies/Afterglow/Anims/GN_Core_Buddies_Afterglow_Idle.psa");
            if (!File.Exists(psaPath)) { Console.WriteLine("BUDDYSCENE_NO_PSA " + psaPath); return 2; }
            var animationStep = BlenderService.AnimationMessage("Afterglow Idle", psaPath, mode: "Replace",
                metadata: null);
            var scene = new
            {
                AssetsRoot = App.AssetsFolder.FullName.Replace("\\", "/"),
                Data = new
                {
                    Name = "Afterglow Buddy Scene",
                    Type = "Scene",
                    Steps = new object[] { buddyStep, animationStep },
                },
            };
            var scenePath = Path.Combine(outDir, "buddy-afterglow-scene.json");
            File.WriteAllText(scenePath, JsonConvert.SerializeObject(scene, Formatting.Indented));
            Console.WriteLine($"BUDDYSCENE wrote={scenePath} parts={buddyData.Parts.Count} " +
                              $"anim={buddyEntry?.Animation} idleFx={buddyEntry?.IdleFx} fireFx={buddyEntry?.FireFx} " +
                              $"psa={psaPath}");
            return 0;
        }

        if (args.Contains("flexscene"))
        {
            const string flexPath = "/Game/Equippables/Totems/Airhorn/Totem_Airhorn_PrimaryAsset";
            var flexEntry = CollectibleCatalog.BuildFlex(vm.Provider, flexPath);
            var flexAsset = CollectibleCatalog.LoadAsset(vm.Provider, flexPath);
            if (flexAsset == null) { Console.WriteLine("FLEXSCENE_NONE " + flexPath); return 1; }
            var flexData = await ExportData.Create(flexAsset, EAssetType.Flex, flexAsset, new ExportChoices(), flexAsset);
            flexData.Name = "Airhorn Flex";
            if (flexEntry != null)
                flexData.Collectible = new ExportData.CollectibleInfo
                {
                    InspectFx = flexEntry.InspectFx,
                    ViewerFx = flexEntry.ViewerFx,
                    Maps = flexEntry.Maps,
                };
            var flexStep = BlenderService.ExportMessage(flexData, new BlenderExportSettings
            {
                ReorientBones = true,
                SceneRole = "gun",
                SceneTarget = null,
            });
            var psaPath = Path.Combine(outDir, "Assets",
                "ShooterGame/Content/Equippables/Totems/Airhorn/Anims/FP_Core_Totems_Airhorn_Idle.psa");
            if (!File.Exists(psaPath)) { Console.WriteLine("FLEXSCENE_NO_PSA " + psaPath); return 2; }
            var animationStep = BlenderService.AnimationMessage("Airhorn Idle", psaPath, mode: "Replace");
            var scene = new
            {
                AssetsRoot = App.AssetsFolder.FullName.Replace("\\", "/"),
                Data = new
                {
                    Name = "Airhorn Flex Scene",
                    Type = "Scene",
                    Steps = new object[] { flexStep, animationStep },
                },
            };
            var scenePath = Path.Combine(outDir, "flex-airhorn-scene.json");
            File.WriteAllText(scenePath, JsonConvert.SerializeObject(scene, Formatting.Indented));
            Console.WriteLine($"FLEXSCENE wrote={scenePath} parts={flexData.Parts.Count} " +
                              $"maps={string.Join(",", flexEntry?.Maps.Select(p => p.Key + ":" + p.Value) ?? Array.Empty<string>())} " +
                              $"inspect={flexEntry?.InspectFx} viewer={flexEntry?.ViewerFx} psa={psaPath}");
            return 0;
        }

        if (args.Contains("finishercatalog"))
        {
            var list = FinisherExport.List(vm.Provider);
            var modelRows = 0;
            var effectOnly = 0;
            var modelInstances = 0;
            var chromas = 0;
            foreach (var finisher in list)
            {
                var count = 0;
                try { count = FinisherExport.Models(vm.Provider, finisher.FxcPath).Count; }
                catch (Exception ex) { Console.WriteLine($"FINISHER_ERROR {finisher.Name} {ex.Message}"); }
                if (count == 0) effectOnly++; else modelRows++;
                modelInstances += count;
                chromas += finisher.Chromas.Count;
            }
            Console.WriteLine($"FINISHERCATALOG folders={list.Count} modelRows={modelRows} effectOnly={effectOnly} " +
                              $"modelInstances={modelInstances} chromas={chromas}");
            foreach (var finisher in list)
                Console.WriteLine($"FINISHER {finisher.Name}|{finisher.Folder}|chromas={finisher.Chromas.Count}|fxc={finisher.FxcPath}");
            return list.Count > 0 ? 0 : 1;
        }

        if (args.Contains("benchmarks"))
        {
            var indexCache = Path.Combine(outDir, "metadata-index.json");
            var indexTimer = System.Diagnostics.Stopwatch.StartNew();
            var index = MetadataIndex.LoadOrBuild(vm.Provider, indexCache, MapExport.LastGameUpdate());
            indexTimer.Stop();
            var animTimer = System.Diagnostics.Stopwatch.StartNew();
            var animations = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers);
            animTimer.Stop();
            var mapTimer = System.Diagnostics.Stopwatch.StartNew();
            var maps = MapCatalog.Build(vm.Provider, AssetCatalog.MapAssets(vm.AssetDataBuffers));
            mapTimer.Stop();
            var process = System.Diagnostics.Process.GetCurrentProcess();
            Console.WriteLine($"BENCH indexMs={indexTimer.ElapsedMilliseconds} fromCache={index.FromCache} " +
                              $"packages={index.Index.Packages} assets={index.Index.Assets} " +
                              $"animCatalogMs={animTimer.ElapsedMilliseconds} animations={animations.Count} " +
                              $"mapCatalogMs={mapTimer.ElapsedMilliseconds} maps={maps.Count} " +
                              $"workingSetMB={process.WorkingSet64 / 1024 / 1024} peakMB={process.PeakWorkingSet64 / 1024 / 1024} " +
                              $"managedMB={GC.GetTotalMemory(false) / 1024 / 1024} cores={Environment.ProcessorCount} " +
                              $"machine={Environment.MachineName}");
            return 0;
        }

        if (args.Contains("fidelityaudit"))
        {
            var cases = new[]
            {
                (Path: "/Game/Characters/Wushu/S0/3P/Models/TP_Wushu_S0_Skelmesh.TP_Wushu_S0_Skelmesh",
                 Label: "Wushu TP LOD0", Vertices: 14627, Indices: 64551, Sections: 4, Texcoords: 2),
                (Path: "/Game/Equippables/Guns/Rifles/AK/Hellfire/Models/GN_AK_Hellfire_Skelmesh.GN_AK_Hellfire_Skelmesh",
                 Label: "AK Hellfire LOD0", Vertices: 8854, Indices: 39090, Sections: 1, Texcoords: 1),
            };
            var failed = 0;
            foreach (var item in cases)
            {
                var mesh = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMesh>(item.Path);
                if (mesh?.LODModels is not { Length: > 0 } lods)
                {
                    Console.WriteLine("FIDELITY_MISSING " + item.Label + " " + item.Path);
                    failed++;
                    continue;
                }
                var lod = lods[0];
                var ok = lod.NumVertices == item.Vertices && (lod.Indices?.Buffer?.Length ?? 0) == item.Indices &&
                         (lod.Sections?.Length ?? 0) == item.Sections && lod.NumTexCoords == item.Texcoords;
                var skeleton = mesh.Skeleton?.Load() as CUE4Parse.UE4.Assets.Exports.Animation.USkeleton;
                Console.WriteLine($"FIDELITY {item.Label} lod0Vertices={lod.NumVertices} lod0Indices={lod.Indices?.Buffer?.Length ?? 0} " +
                                  $"sections={lod.Sections?.Length ?? 0} texcoords={lod.NumTexCoords} lods={lods.Length} " +
                                  $"bones={skeleton?.BoneCount ?? 0} sockets={skeleton?.Sockets.Length ?? 0} " +
                                  $"expected={item.Vertices}/{item.Indices}/{item.Sections}/{item.Texcoords} ok={ok}");
                if (!ok) failed++;
            }
            Console.WriteLine($"FIDELITY_TOTAL cases={cases.Length} failed={failed}");
            return failed == 0 ? 0 : 1;
        }

        if (args.Contains("mapanimations"))
        {
            var terms = args.SkipWhile(a => a != "mapanimations").Skip(1).ToList();
            var filter = terms.FirstOrDefault() ?? "";
            var maps = MapCatalog.Build(vm.Provider, AssetCatalog.MapAssets(vm.AssetDataBuffers))
                .Where(map => string.IsNullOrEmpty(filter) ||
                              map.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                              map.MapUrl.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var props = maps.SelectMany(map => MapAnimationCatalog.Build(vm.Provider, map)).ToList();
            Console.WriteLine($"MAPANIMATIONS maps={maps.Count} props={props.Count} " +
                              $"mapsWithProps={props.Select(prop => prop.Map).Distinct(StringComparer.OrdinalIgnoreCase).Count()}");
            foreach (var prop in props.Take(30))
                Console.WriteLine($"MAPANIM {prop.Map}|{prop.Level}|{prop.Actor}|mesh={prop.MeshPath}|anim={prop.AnimationPath}|rate={prop.PlayRate}");
            return props.Count > 0 ? 0 : 1;
        }

        if (args.Contains("mapscene"))
        {
            var map = MapCatalog.Build(vm.Provider, AssetCatalog.MapAssets(vm.AssetDataBuffers))
                .FirstOrDefault(item => item.Name.Contains("Ascent", StringComparison.OrdinalIgnoreCase));
            if (map == null) { Console.WriteLine("MAPSCENE_NO_MAP"); return 1; }
            var prop = MapAnimationCatalog.Build(vm.Provider, map).FirstOrDefault();
            if (prop == null) { Console.WriteLine("MAPSCENE_NO_PROP"); return 2; }
            var meshName = prop.MeshPath[(prop.MeshPath.LastIndexOf('.') + 1)..];
            var meshPackage = prop.MeshPath[..prop.MeshPath.LastIndexOf('.')];
            var mesh = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMesh>(
                meshPackage + "." + meshName);
            if (mesh == null) { Console.WriteLine("MAPSCENE_NO_MESH " + prop.MeshPath); return 3; }
            var propData = new ExportData { Name = "SwitchRoom Prop", Type = "Prop" };
            ExportHelpers.Mesh(mesh, propData.Parts);
            await Task.WhenAll(ExportHelpers.Tasks);
            ExportHelpers.Tasks.Clear();
            var animName = prop.AnimationPath[(prop.AnimationPath.LastIndexOf('.') + 1)..];
            var animPackage = prop.AnimationPath[..prop.AnimationPath.LastIndexOf('.')];
            var animation = new AnimationItem(animPackage, animName);
            var psa = await AnimationExport.ExportPsa(animation);
            if (psa == null) { Console.WriteLine("MAPSCENE_NO_PSA"); return 4; }
            var propStep = BlenderService.ExportMessage(propData, new BlenderExportSettings
            {
                ReorientBones = true,
                SceneRole = "ability",
                SceneTarget = null,
            });
            var animStep = BlenderService.AnimationMessage("SwitchRoom Anim", psa, mode: "Replace");
            var scene = new
            {
                AssetsRoot = App.AssetsFolder.FullName.Replace("\\", "/"),
                Data = new { Name = "Ascent SwitchRoom Prop", Type = "Scene", Steps = new object[] { propStep, animStep } },
            };
            var scenePath = Path.Combine(outDir, "ascent-switchroom-scene.json");
            File.WriteAllText(scenePath, JsonConvert.SerializeObject(scene, Formatting.Indented));
            Console.WriteLine($"MAPSCENE wrote={scenePath} prop={prop.Actor} mesh={prop.MeshPath} anim={prop.AnimationPath} psa={psa}");
            return 0;
        }

        if (args.Contains("mapcatalog"))
        {
            var mapAssets = AssetCatalog.MapAssets(vm.AssetDataBuffers);
            var maps = MapCatalog.Build(vm.Provider, mapAssets);
            var ascent = maps.FirstOrDefault(map => map.MapUrl.EndsWith("/Ascent/Ascent", StringComparison.OrdinalIgnoreCase));
            Console.WriteLine($"MAPCATALOG assets={mapAssets.Count} rows={maps.Count} " +
                              $"named={maps.Count(map => map.Name.Length > 0)} " +
                              $"described={maps.Count(map => map.Description.Length > 0 || map.Narrative.Length > 0)} " +
                              $"coords={maps.Count(map => map.Coordinates.Length > 0)} " +
                              $"modeTags={maps.Count(map => map.ModeTags.Count > 0)} " +
                              $"uuids={maps.Count(map => map.Uuid.Length > 0)} " +
                              $"sublevels={maps.Sum(map => map.Sublevels)} " +
                              $"levelTree={maps.Sum(map => map.LevelPaths.Count)} " +
                              $"persistent={maps.Sum(map => map.PersistentLevels)} " +
                              $"streaming={maps.Sum(map => map.StreamingLevels)} " +
                              $"visual={maps.Sum(map => map.VisualLevels)} " +
                              $"builtData={maps.Sum(map => map.BuiltData)} " +
                              $"lightmapTextures={maps.Sum(map => map.LightmapTextures)} " +
                              $"ubulk={maps.Sum(map => map.Ubulk)} " +
                              $"ascent={(ascent == null ? "none" : $"{ascent.Sublevels}/{ascent.BuiltData}/{ascent.Ubulk}")}");
            foreach (var map in maps)
                Console.WriteLine($"MAP {map.Name}|{map.MapUrl}|sublevels={map.Sublevels}|built={map.BuiltData}|ubulk={map.Ubulk}|" +
                                  $"coords={map.Coordinates}|tags={string.Join(",", map.ModeTags)}|uuid={map.Uuid}");
            return maps.Count > 0 ? 0 : 1;
        }

        if (args.Contains("displayaudit"))
        {
            var result = DisplayMetadataCatalog.Build(vm.Provider, vm.AssetDataBuffers);
            Console.WriteLine($"DISPLAYAUDIT nonEmpty={result.Total.NonEmpty} resolved={result.Total.Resolved} " +
                              $"absent={result.Total.Absent} missing={result.Total.Missing.Count} " +
                              $"kinds={result.Kinds.Count}");
            foreach (var (kind, counts) in result.Kinds.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
                Console.WriteLine($"DISPLAYAUDIT_KIND {kind} nonEmpty={counts.NonEmpty} resolved={counts.Resolved} " +
                                  $"absent={counts.Absent} missing={counts.Missing.Count}");
            foreach (var missing in result.Total.Missing.Take(20))
                Console.WriteLine("DISPLAYAUDIT_MISSING " + missing);
            return result.Total.NonEmpty == result.Total.Resolved ? 0 : 1;
        }

        if (args.Contains("negcorpus"))
        {
            return RunNegativeCorpus(vm.Provider);
        }

        if (args.Contains("abilityslotaudit"))
        {
            var primaryPaths = vm.Provider.Files.Keys
                .Where(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                              key[(key.LastIndexOf('/') + 1)..].StartsWith("AbilityPrimaryAsset_", StringComparison.OrdinalIgnoreCase))
                .Select(AssetIndex.NormalizePackagePath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var missing = new List<string>();
            var placeholders = new List<string>();
            var unresolvedNames = new List<string>();
            var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var primary in primaryPaths)
            {
                var result = AnimationRelationships.ForAbility(vm.Provider, primary);
                if (result == null || result.Entries.Count == 0) continue;
                foreach (var entry in result.Entries)
                {
                    var entryPath = entry.ObjectPath;
                    targets.Add(entryPath);
                    if (AbilitySlotCensus.IsPlaceholder(entryPath))
                    {
                        placeholders.Add(primary + " " + entry.Map + "/" + entry.Slot);
                        continue;
                    }
                    if (!entryPath.StartsWith("/Game/", StringComparison.OrdinalIgnoreCase) &&
                        !entryPath.StartsWith("ShooterGame/", StringComparison.OrdinalIgnoreCase))
                    {
                        unresolvedNames.Add(primary + " " + entry.Map + "/" + entry.Slot + " -> " + entryPath);
                        continue;
                    }
                    var key = entryPath.StartsWith("/Game/", StringComparison.OrdinalIgnoreCase)
                        ? "ShooterGame/Content/" + entryPath["/Game/".Length..]
                        : entryPath;
                    var dot = key.LastIndexOf('.');
                    var slash = key.LastIndexOf('/');
                    if (dot > slash) key = key[..dot];
                    if (!vm.Provider.Files.ContainsKey(key + ".uasset")) missing.Add(primary + " " + entry.Map + "/" + entry.Slot + " -> " + entryPath);
                }
            }
            var census = AbilitySlotCensus.Build(vm.Provider, primaryPaths);
            Console.WriteLine($"ABILITYSLOTAUDIT owners={census.Owners} ownersWithSlots={census.OwnersWithSlots} " +
                              $"entries={census.Raw} distinctTargets={targets.Count} missing={missing.Count} " +
                              $"placeholders={census.Placeholders} unresolvedNames={unresolvedNames.Count}");
            Console.WriteLine($"ABILITYSLOTAUDIT_METRICS rootRepresentative={census.Representative} " +
                              $"rootRepresentativeClean={census.RepresentativeClean} rootUnion={census.Union} " +
                              $"rootUnionClean={census.UnionClean} roots={census.Roots}");
            Console.WriteLine("ABILITYSLOTAUDIT_CENSUS " + census.Text);
            foreach (var row in census.RootStats.OrderByDescending(row => row.Representative).Take(12))
                Console.WriteLine($"ABILITYSLOT_ROOT {row.Root} representative={row.Representative} " +
                                  $"clean={row.RepresentativeClean} objects={row.Objects}");
            foreach (var item in missing.Take(12)) Console.WriteLine("ABILITYSLOT_MISSING " + item);
            foreach (var item in unresolvedNames.Take(12)) Console.WriteLine("ABILITYSLOT_UNRESOLVED " + item);
            foreach (var item in placeholders.Take(12)) Console.WriteLine("ABILITYSLOT_PLACEHOLDER " + item);
            return missing.Count == 0 && unresolvedNames.Count == 0 ? 0 : 1;
        }

        if (args.Contains("weaponslotaudit"))
        {
            var skins = AssetCatalog.WeaponSkins(vm.AssetDataBuffers);
            var entries = 0;
            var missing = new List<string>();
            var placeholders = new List<string>();
            var unresolvedNames = new List<string>();
            var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var skinsWithSlots = 0;
            var meleeSkins = 0;
            var meleeEntries = 0;
            foreach (var skin in skins)
            {
                var isMelee = skin.Contains("/Equippables/Melee/", StringComparison.OrdinalIgnoreCase);
                if (isMelee) meleeSkins++;
                var result = AnimationRelationships.ForWeapon(vm.Provider, skin);
                if (result == null || result.Entries.Count == 0) continue;
                skinsWithSlots++;
                foreach (var entry in result.Entries)
                {
                    entries++;
                    if (isMelee) meleeEntries++;
                    var target = entry.ObjectPath;
                    targets.Add(target);
                    if (target.Contains("FP_NullAdd", StringComparison.OrdinalIgnoreCase) ||
                        target.Equals("None", StringComparison.OrdinalIgnoreCase))
                    {
                        placeholders.Add(skin + " " + entry.Map + "/" + entry.Slot);
                        continue;
                    }
                    if (!target.StartsWith("/Game/", StringComparison.OrdinalIgnoreCase) &&
                        !target.StartsWith("ShooterGame/", StringComparison.OrdinalIgnoreCase))
                    {
                        unresolvedNames.Add(skin + " " + entry.Map + "/" + entry.Slot + " -> " + target);
                        continue;
                    }
                    var key = target.StartsWith("/Game/", StringComparison.OrdinalIgnoreCase)
                        ? "ShooterGame/Content/" + target["/Game/".Length..]
                        : target;
                    var dot = key.LastIndexOf('.');
                    var slash = key.LastIndexOf('/');
                    if (dot > slash) key = key[..dot];
                    if (!vm.Provider.Files.ContainsKey(key + ".uasset"))
                        missing.Add(skin + " " + entry.Map + "/" + entry.Slot + " -> " + target);
                }
            }
            Console.WriteLine($"WEAPONSLOTAUDIT skins={skins.Count} skinsWithSlots={skinsWithSlots} entries={entries} " +
                              $"meleeSkins={meleeSkins} meleeEntries={meleeEntries} " +
                              $"distinctTargets={targets.Count} missing={missing.Count} placeholders={placeholders.Count} " +
                              $"unresolvedNames={unresolvedNames.Count}");
            foreach (var item in missing.Take(12)) Console.WriteLine("WEAPONSLOT_MISSING " + item);
            foreach (var item in unresolvedNames.Take(12)) Console.WriteLine("WEAPONSLOT_UNRESOLVED " + item);
            return missing.Count == 0 && unresolvedNames.Count == 0 ? 0 : 1;
        }

        if (args.Contains("oneshotaudit"))
        {
            var items = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers);
            var names = items.Select(item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            int arm = 0, exact = 0, bsae = 0, unknown = 0;
            foreach (var item in items.Where(item =>
                         (item.Name.StartsWith("FP_", StringComparison.OrdinalIgnoreCase) ||
                          item.Name.StartsWith("TP_", StringComparison.OrdinalIgnoreCase)) &&
                         AnimationPairs.IsOneShot(item.Name)))
            {
                arm++;
                var gun = AnimationPairs.ResolveGunClip(item.Name, names);
                if (gun == null) unknown++;
                else if (string.Equals(AnimationPairs.GunClipName(item.Name), gun, StringComparison.OrdinalIgnoreCase)) exact++;
                else bsae++;
            }
            Console.WriteLine($"ONESHOTAUDIT armOneShots={arm} exact={exact} baseS0={bsae} unresolved={unknown} " +
                              $"classified={exact + bsae + unknown}");
            return 0;
        }

        if (args.Contains("metaindex"))
        {
            var indexPath = Path.Combine(outDir, "metadata-index.json");
            var result = MetadataIndex.LoadOrBuild(vm.Provider, indexPath, MapExport.LastGameUpdate(),
                (done, total) =>
                {
                    if (done % 10000 == 0 || done == total)
                        Console.WriteLine("METAINDEX_PROGRESS " + done + "/" + total);
                });
            Console.WriteLine($"METAINDEX packages={result.Index.Packages} assets={result.Index.Assets} " +
                              $"providerBytes={result.Index.ProviderBytes} " +
                              $"classes={result.Index.Classes} animations={result.Index.Animations.Count} " +
                              $"scanned={result.Scanned} failed={result.Failed} errors={result.Errors.Count} " +
                              $"stopped={result.Stopped} fromCache={result.FromCache} " +
                              $"added={result.Added} changed={result.Changed} deleted={result.Deleted} " +
                              $"elapsedMs={result.ElapsedMilliseconds} cache={result.CachePath}");
            foreach (var error in result.Errors.Take(5)) Console.WriteLine("METAINDEX_ERROR " + error.Describe());
            Console.WriteLine($"METAINDEX_DEPS importRefs={result.Index.ImportRefs} softPathRefs={result.Index.SoftPathRefs} " +
                              $"dependsRefs={result.Index.DependsRefs} packagesWithImports={result.Index.PackagesWithImports} " +
                              $"fingerprints={(result.FromCache ? "cached" : result.FingerprintCount.ToString())} " +
                              $"builtAt={result.Index.BuiltAtUtc:O} " +
                              $"fingerprintCache={result.FingerprintPath}");
            var top = result.Index.ClassCounts.OrderByDescending(pair => pair.Value).Take(12);
            foreach (var (className, count) in top)
                Console.WriteLine($"METAINDEX_CLASS {className} {count}");
            return result.Failed == 0 ? 0 : 1;
        }

        if (args.Contains("animindex"))
        {
            var indexPath = Path.Combine(outDir, "animation-index.json");
            var result = AnimationIndex.LoadOrBuild(vm.Provider, indexPath, MapExport.LastGameUpdate(),
                (done, total) =>
                {
                    if (done % 10000 == 0 || done == total)
                        Console.WriteLine("ANIMINDEX_PROGRESS " + done + "/" + total);
                });
            var pathOnly = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers);
            var pathKeys = pathOnly.Select(item =>
                    AssetIndex.NormalizePackagePath(item.ObjectPath) + "|" + item.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var indexed = AnimationCatalog.Build(vm.Provider, vm.AssetDataBuffers, result.Index.Entries);
            var missing = result.Index.Entries.Where(entry =>
                    !pathKeys.Contains(AssetIndex.NormalizePackagePath(entry.Package) + "|" + entry.Name))
                .OrderBy(entry => entry.Package, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var summary = new
            {
                Packages = result.Packages,
                Scanned = result.Scanned,
                Failed = result.Failed,
                FromCache = result.FromCache,
                IndexedAssets = result.Index.Entries.Count,
                PathCatalogAssets = pathOnly.Count,
                IndexedCatalogAssets = indexed.Count,
                MissingFromPathScan = missing.Count,
                Missing = missing.Select(entry => new
                {
                    entry.Package,
                    entry.Name,
                    entry.Class,
                }).ToList(),
                Failures = result.Failures,
            };
            var outputPath = Path.Combine(outDir, "animindex.json");
            File.WriteAllText(outputPath, JsonConvert.SerializeObject(summary, Formatting.Indented));
            Console.WriteLine("ANIMINDEX packages=" + result.Packages + " scanned=" + result.Scanned +
                              " failed=" + result.Failed + " from_cache=" + result.FromCache +
                              " indexed=" + result.Index.Entries.Count + " path_catalog=" + pathOnly.Count +
                              " indexed_catalog=" + indexed.Count + " missing_from_path=" + missing.Count +
                              " wrote=" + outputPath);
            foreach (var entry in missing.Take(40))
                Console.WriteLine("ANIMINDEX_MISSING " + entry.Class + " " + entry.Package + "." + entry.Name);
            return result.Failed == 0 ? 0 : 1;
        }

        if (Environment.GetCommandLineArgs().Contains("animregistry"))
        {
            var registry = vm.AssetDataBuffers.Where(a => a is not null).ToList();
            var animSequences = registry.Count(a => a.AssetClass.Text == "AnimSequence");
            var animMontages = registry.Count(a => a.AssetClass.Text == "AnimMontage");
            var files = vm.Provider.Files.Keys.Count(k =>
                k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                k.Contains("/anim", StringComparison.OrdinalIgnoreCase));
            Console.WriteLine($"ANIM_REGISTRY total={registry.Count} sequences={animSequences} montages={animMontages} files={files}");
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("animinventory"))
        {
            var files = vm.Provider.Files.Keys
                .Where(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                            k.Contains("/anim", StringComparison.OrdinalIgnoreCase))
                .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var names = files.Select(Path.GetFileNameWithoutExtension).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            var byPrefix = names.GroupBy(n => n.Split('_')[0].ToUpperInvariant())
                .OrderByDescending(g => g.Count()).ToList();
            Console.WriteLine("ANIM_TOTAL " + names.Count);
            foreach (var group in byPrefix)
                Console.WriteLine($"ANIM_PREFIX {group.Key} {group.Count()}");

            static string Action(string name)
            {
                var parts = name.Split('_');
                return parts.Length > 0 ? parts[^1] : name;
            }

            static bool IsCoreGun(string name) =>
                name.StartsWith("FP_Core_", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("TP_Core_", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("GN_Core_", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("GNTP_Core_", StringComparison.OrdinalIgnoreCase);

            var set = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var gunNames = names.Where(n => n.StartsWith("GN_", StringComparison.OrdinalIgnoreCase) ||
                                            n.StartsWith("GNTP_", StringComparison.OrdinalIgnoreCase))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var records = names.Select(name =>
            {
                var weapon = name.Split('_').FirstOrDefault(p => p.Equals("AK", StringComparison.OrdinalIgnoreCase) ||
                                                                 p.Equals("Burst", StringComparison.OrdinalIgnoreCase) ||
                                                                 p.Equals("Carbine", StringComparison.OrdinalIgnoreCase) ||
                                                                 p.Equals("DMR", StringComparison.OrdinalIgnoreCase) ||
                                                                 p.Equals("Pistol", StringComparison.OrdinalIgnoreCase) ||
                                                                 p.Equals("Shotgun", StringComparison.OrdinalIgnoreCase) ||
                                                                 p.Equals("SMG", StringComparison.OrdinalIgnoreCase) ||
                                                                 p.Equals("LMG", StringComparison.OrdinalIgnoreCase) ||
                                                                 p.Equals("Sniper", StringComparison.OrdinalIgnoreCase) ||
                                                                 p.Equals("Melee", StringComparison.OrdinalIgnoreCase));
                var gunPair = AnimationPairs.ResolveGunClip(name, gunNames);
                var isGunAction = new[] { "Equip", "Fire", "Reload", "Inspect" }
                    .Any(action => name.Contains("_" + action, StringComparison.OrdinalIgnoreCase));
                return new
                {
                    Name = name,
                    Prefix = name.Split('_')[0],
                    Weapon = weapon,
                    Action = Action(name),
                    IsGunAction = isGunAction,
                    IsUpper = name.EndsWith("_UB", StringComparison.OrdinalIgnoreCase),
                    IsLower = name.EndsWith("_LB", StringComparison.OrdinalIgnoreCase),
                    IsMontage = name.Contains("_Montage", StringComparison.OrdinalIgnoreCase),
                    IsAdditive = name.Contains("Add", StringComparison.OrdinalIgnoreCase) ||
                                 name.Contains("Pose", StringComparison.OrdinalIgnoreCase),
                    GunPair = gunPair,
                    PairExists = gunPair != null,
                    CoreGun = IsCoreGun(name),
                };
            }).ToList();
            var missing = records.Where(r => r.IsGunAction && r.CoreGun && r.GunPair == null)
                .Select(r => new { r.Name, r.Prefix, r.Weapon }).ToList();
            var fpActions = records.Where(r => r.Prefix.Equals("FP", StringComparison.OrdinalIgnoreCase) &&
                                               r.IsGunAction && r.CoreGun).ToList();
            var tpActions = records.Where(r => r.Prefix.Equals("TP", StringComparison.OrdinalIgnoreCase) &&
                                               r.IsGunAction && r.CoreGun).ToList();
            var inventoryDir = @"C:\Users\WH04M1\AppData\Local\Temp\opencode\anim-inventory";
            Directory.CreateDirectory(inventoryDir);
            var jsonPath = Path.Combine(inventoryDir, "inventory.json");
            File.WriteAllText(jsonPath, JsonConvert.SerializeObject(new
                {
                    Total = names.Count, Records = records, MissingCorePairs = missing,
                    FpPaired = fpActions.Count(r => r.GunPair != null), FpActions = fpActions.Count,
                    TpPaired = tpActions.Count(r => r.GunPair != null), TpActions = tpActions.Count
                }, Newtonsoft.Json.Formatting.Indented));
            Console.WriteLine("ANIM_INVENTORY " + jsonPath);
            Console.WriteLine($"ANIM_PAIR_FP {fpActions.Count(r => r.GunPair != null)}/{fpActions.Count}");
            Console.WriteLine($"ANIM_PAIR_TP {tpActions.Count(r => r.GunPair != null)}/{tpActions.Count}");
            Console.WriteLine("ANIM_MISSING_CORE_PAIRS " + missing.Count);
            foreach (var row in missing.Take(40)) Console.WriteLine($"ANIM_MISSING {row.Name} ({row.Prefix}/{row.Weapon})");
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("listanim"))
        {
            var packages = new[]
            {
                "ShooterGame/Content/Characters/_Core/1P/Anims/Rifle/FP_Rifle_Idle",
                "ShooterGame/Content/Characters/_Core/1P/Anims/Rifle/FP_Core_Rifle_Idle_Additive",
                "ShooterGame/Content/Characters/_Core/1P/Anims/Rifle/FP_Core_Rifle_Idle_Pose",
                "ShooterGame/Content/Characters/_Core/3P/Anims/Rifle/Core_Rifle_Idle",
                "ShooterGame/Content/Characters/_Core/3P/Anims/TP_Core_Idle_UB",
                "ShooterGame/Content/Characters/_Core/3P/Anims/TP_Core_Idle_LB",
                "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_IdlePose",
                "ShooterGame/Content/Equippables/Guns/Rifles/Burst/S0/1P/Anims/FP_Core_Burst_S0_IdleAdd",
                "ShooterGame/Content/Equippables/Guns/Rifles/Carbine/S0/1P/Anims/FP_Core_Carbine_S0_AimOffset",
                "ShooterGame/Content/Equippables/Guns/Rifles/Carbine/S0/1P/Anims/FP_Core_Carbine_S0_AimOffset2",
                "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_GunDownPose",
                "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/3P/Anims/TP_Core_AK_S0_IdlePose_UB",
                "ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/3P/Anims/TP_Core_AK_UB_AimOffset",
            };
            foreach (var package in packages)
            {
                Console.WriteLine("ANIMPKG " + package);
                foreach (var export in vm.Provider.LoadPackageObjects(package))
                {
                    Console.WriteLine("  EXPORT " + export.Name + " :: " + export.ExportType);
                    if (export is CUE4Parse.UE4.Assets.Exports.Animation.UAnimSequence sequence)
                        Console.WriteLine("    SEQ frames=" + sequence.NumFrames + " len=" + sequence.SequenceLength +
                                          " additive=" + sequence.AdditiveAnimType + " skeleton=" +
                                          (sequence.Skeleton?.Load<CUE4Parse.UE4.Assets.Exports.Animation.USkeleton>()?.Name ?? "null"));
                    if (export is CUE4Parse.UE4.Objects.Engine.Animation.UBlendSpaceBase blendSpace)
                    {
                        foreach (var sample in blendSpace.SampleData)
                        {
                            var animation = sample.Animation?.Load<UObject>();
                            Console.WriteLine("    SAMPLE " + sample.SampleValue + " -> " +
                                              (animation?.Name ?? "null") + " :: " + (animation?.ExportType ?? "null"));
                        }
                    }
                }
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("exportanim"))
        {
            var items = new[]
            {
                ("ShooterGame/Content/Characters/_Core/1P/Anims/Rifle/FP_Rifle_Idle", "FP_Rifle_Idle"),
                ("ShooterGame/Content/Characters/_Core/1P/Anims/Rifle/FP_Core_Rifle_Idle_Additive", "FP_Core_Rifle_Idle_Additive"),
                ("ShooterGame/Content/Characters/_Core/1P/Anims/Rifle/FP_Core_Rifle_Idle_Pose", "FP_Core_Rifle_Idle_Pose"),
                ("ShooterGame/Content/Characters/_Core/1P/Anims/Pistol/FP_Pistol_GunDown_Additive", "FP_Pistol_GunDown_Additive"),
                ("ShooterGame/Content/Characters/_Core/3P/Anims/Rifle/Core_Rifle_Idle", "Core_Rifle_Idle"),
                ("ShooterGame/Content/Characters/_Core/3P/Anims/Rifle/Rifle_Fire", "Rifle_Fire"),
                ("ShooterGame/Content/Characters/_Core/3P/Anims/TP_Core_Idle_UB", "TP_Core_Idle_UB"),
                ("ShooterGame/Content/Characters/_Core/3P/Anims/TP_Core_Idle_LB", "TP_Core_Idle_LB"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_IdlePose", "FP_Core_AK_S0_IdlePose"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/Burst/S0/1P/Anims/FP_Core_Burst_S0_IdleAdd", "FP_Core_Burst_S0_IdleAdd"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/Carbine/S0/1P/Anims/FP_Core_Carbine_S0_AimOffset", "FP_Core_Carbine_S0_AimOffset"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/Carbine/S0/1P/Anims/FP_Core_Carbine_S0_AimOffset2", "FP_Core_Carbine_S0_AimOffset2"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_GunDownPose", "FP_Core_AK_S0_GunDownPose"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/3P/Anims/TP_Core_AK_S0_IdlePose_UB", "TP_Core_AK_S0_IdlePose_UB"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/3P/Anims/TP_Core_AK_UB_AimOffset", "TP_Core_AK_UB_AimOffset"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/GN_Core_AK_S0_Equip", "GN_Core_AK_S0_Equip"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/GN_Core_AK_S0_Fire", "GN_Core_AK_S0_Fire"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/GN_Core_AK_S0_Reload", "GN_Core_AK_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_Equip", "FP_Core_AK_S0_Equip"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_Reload", "FP_Core_AK_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_Fire", "FP_Core_AK_S0_Fire"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/1P/Anims/FP_Core_AK_S0_Inspect", "FP_Core_AK_S0_Inspect"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/3P/Anims/TP_Core_AK_S0_Reload_UB", "TP_Core_AK_S0_Reload_UB"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/3P/Anims/TP_Core_AK_S0_Reload_LB", "TP_Core_AK_S0_Reload_LB"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/S0/3P/Anims/GNTP_Core_AK_S0_Reload", "GNTP_Core_AK_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/Burst/S0/3P/Anims/TP_Core_Burst_S0_Equip_UB", "TP_Core_Burst_S0_Equip_UB"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/Burst/S0/3P/Anims/TP_Core_Burst_S0_Equip_LB", "TP_Core_Burst_S0_Equip_LB"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/Burst/S0/3P/Anims/GNTP_Core_Burst_S0_Equip", "GNTP_Core_Burst_S0_Equip"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/Carbine/S0/3P/Anims/TP_Core_Carbine_S0_Reload_UB", "TP_Core_Carbine_S0_Reload_UB"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/Carbine/S0/3P/Anims/TP_Core_Carbine_S0_Reload_LB", "TP_Core_Carbine_S0_Reload_LB"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/Carbine/S0/3P/Anims/GNTP_Core_Carbine_S0_Reload", "GNTP_Core_Carbine_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/Anims/FP_Core_AK_Hellfire_Equip_Montage_Lv3", "FP_Core_AK_Hellfire_Equip_Montage_Lv3"),
                ("ShooterGame/Content/Equippables/Guns/Rifles/AK/Afterglow/Anims/FP_Core_AK_Afterglow_Reload_Montage", "FP_Core_AK_Afterglow_Reload_Montage"),
                ("ShooterGame/Content/Equippables/Guns/Sidearms/BasePistol/S0/1P/Anims/FP_Core_BasePistol_S0_Reload", "FP_Core_BasePistol_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/Sidearms/BasePistol/S0/1P/Anims/GN_Core_BasePistol_S0_Reload", "GN_Core_BasePistol_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/SubMachineGuns/MP5/S0/1P/Anims/FP_Core_MP5_S0_Reload", "FP_Core_MP5_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/SubMachineGuns/MP5/S0/1P/Anims/GN_Core_MP5_S0_Reload", "GN_Core_MP5_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/SniperRifles/Boltsniper/S0/1P/Anims/FP_Core_Boltsniper_S0_Reload", "FP_Core_Boltsniper_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/SniperRifles/Boltsniper/S0/1P/Anims/GN_Core_Boltsniper_S0_Reload", "GN_Core_Boltsniper_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/Shotguns/AutoShotgun/S0/1P/Anims/FP_Core_AutoShotgun_S0_Reload", "FP_Core_AutoShotgun_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/Shotguns/AutoShotgun/S0/1P/Anims/GN_Core_AutoShotgun_S0_Reload", "GN_Core_AutoShotgun_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/HvyMachineGuns/LMG/S0/1P/Anims/FP_Core_LMG_S0_Reload", "FP_Core_LMG_S0_Reload"),
                ("ShooterGame/Content/Equippables/Guns/HvyMachineGuns/LMG/S0/1P/Anims/GN_Core_LMG_S0_Reload", "GN_Core_LMG_S0_Reload"),
            };
            foreach (var (package, name) in items)
            {
                var item = new ValorantPorting.Views.Controls.AnimationItem(package, name);
                var psa = await ValorantPorting.Export.AnimationExport.ExportPsa(item);
                Console.WriteLine("PSA " + name + " " + (psa ?? "null"));
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("inspectstyle"))
        {
            foreach (var chroma in new[] { "v1", "v2", "v3" })
            {
                var package = "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/Chromas/" + chroma +
                              "/AK_Hellfire_" + chroma + "_PrimaryAsset";
                var styleClass = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(
                    package + ".AK_Hellfire_" + chroma + "_PrimaryAsset_C");
                var cdo = styleClass?.ClassDefaultObject.Load();
                Console.WriteLine("STYLE " + chroma + " " + (cdo?.Name ?? "null") + " props=" +
                                  string.Join(",", cdo?.Properties.Select(p => p.Name.Text) ?? Array.Empty<string>()));
                if (cdo != null)
                {
                    foreach (var key in new[] { "EquippableSkinChroma", "MaterialOverrides", "1p MaterialOverrides",
                                                 "1p Material Overrides", "3p Material Overrides" })
                    {
                        var value = cdo.GetOrDefault<UObject>(key);
                        Console.WriteLine("  " + key + " -> " + (value?.Name ?? "null") + " :: " + (value?.ExportType ?? "null"));
                    }
                    if (cdo.GetOrDefault<UObject>("EquippableSkinChroma") is CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass chromaClass)
                    {
                        var chromaCdo = chromaClass.ClassDefaultObject.Load();
                        Console.WriteLine("  CHROMA_PROPS " + string.Join(",", chromaCdo.Properties.Select(p => p.Name.Text)));
                        foreach (var key in new[] { "MaterialOverrides", "1p MaterialOverrides", "1p Material Overrides",
                                                     "3p Material Overrides", "1pMagazine MaterialOverrides" })
                        {
                            var list = chromaCdo.GetOrDefault<CUE4Parse.UE4.Assets.Exports.Material.UMaterialInstanceConstant[]>(key);
                            Console.WriteLine("    CHROMA " + key + " count=" + (list?.Length ?? 0));
                        }
                    }
                }
            }
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("listcore"))
        {
            foreach (var key in vm.Provider.Files.Keys
                         .Where(k => k.Contains("Characters/_Core/1P/Anims/", StringComparison.OrdinalIgnoreCase) ||
                                     k.Contains("Characters/_Core/3P/Anims/", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(k => k))
                Console.WriteLine("CORE " + key);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("listall"))
        {
            var commandLine = Environment.GetCommandLineArgs();
            var filter = commandLine.SkipWhile(a => a != "listall").Skip(1).FirstOrDefault() ?? "Characters/Wushu/";
            foreach (var key in vm.Provider.Files.Keys
                         .Where(k => k.Contains(filter, StringComparison.OrdinalIgnoreCase))
                         .OrderBy(k => k))
                Console.WriteLine("ALL " + key);
            return 0;
        }

        if (Environment.GetCommandLineArgs().Contains("list"))
        {
            foreach (var key in vm.Provider.Files.Keys
                         .Where(k => k.Contains("PrimaryAsset", StringComparison.OrdinalIgnoreCase))
                         .Where(k => k.Contains("Equippables/Guns/", StringComparison.OrdinalIgnoreCase) ||
                                     k.Contains("Characters/", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(k => k))
                Console.WriteLine("ASSET " + key);
            return 0;
        }

        const string basePath = "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset";
        const string goldPath = "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/Chromas/v3/AK_Hellfire_v3_PrimaryAsset";
        foreach (var packagePath in new[] { basePath, goldPath })
        {
            Console.WriteLine("PACKAGE " + packagePath);
            foreach (var export in vm.Provider.LoadPackageObjects(packagePath))
                Console.WriteLine("  EXPORT " + export.Name + " :: " + export.ExportType);
        }
        var baseClass = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(
            basePath + ".AK_Hellfire_PrimaryAsset_C");
        var gold = vm.Provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass>(
            goldPath + ".AK_Hellfire_v3_PrimaryAsset_C");
        var baseAsset = baseClass?.ClassDefaultObject.Load();
        Console.WriteLine("BASE " + (baseAsset?.ExportType ?? "null") + " GOLD " + (gold?.ExportType ?? "null"));
        if (baseAsset == null || gold == null)
        {
            Console.WriteLine("ASSET_LOAD_FAILED");
            return 3;
        }

        var data = await ExportData.Create(baseAsset, EAssetType.Weapon, gold,
            new ExportChoices(4, ECharacterModels.All), baseAsset);
        var settings = new BlenderExportSettings
        {
            ReorientBones = false,
            SceneRole = "gun",
            SceneTarget = "agent:TP",
            AnimationFilterKey = "weapon|Equippables/Guns/Rifles/AK/|Primordium Vandal",
        };
        var message = BlenderService.ExportMessage(data, settings);
        var json = JsonConvert.SerializeObject(message);
        var path = Path.Combine(outDir, "gold-gun.json");
        File.WriteAllText(path, json);
        Console.WriteLine("WROTE " + path + " bytes=" + json.Length + " parts=" + data.Parts.Count);
        Console.WriteLine("ASSETS " + App.AssetsFolder.FullName);
        return 0;
    }

    private static int RunNegativeCorpus(CUE4Parse.FileProvider.IFileProvider provider)
    {
        var passed = 0;
        var failed = 0;
        void Check(string label, bool condition)
        {
            if (condition) { passed++; return; }
            failed++;
            Console.WriteLine("NEGCORPUS_FAIL " + label);
        }

        var realKey = provider.Files.Keys
            .Where(item => item.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
            .Where(item => provider.Files[item] is { Size: > 512 and < 2_000_000 })
            .OrderBy(item => provider.Files[item]!.Size)
            .FirstOrDefault();
        if (realKey != null && provider.TryLoadPackage(realKey, out var realPackage))
        {
            var realDefects = AssetDiagnostics.CheckPackage(realPackage,
                AssetIndex.NormalizePackagePath(realKey), provider.Files[realKey]?.Size ?? 0);
            Console.WriteLine($"NEGCORPUS_REAL package={realKey} defects={realDefects.Count}");
            foreach (var defect in realDefects.Take(5)) Console.WriteLine("NEGCORPUS_DEFECT " + defect.Describe());
            Check("valid package has no defects", realDefects.Count == 0);
        }
        else
        {
            Console.WriteLine("NEGCORPUS_REAL skipped");
        }

        var truncatedSummary = new FPackageFileSummary
        {
            TotalHeaderSize = 101,
            NameCount = 1,
            NameOffset = 50,
            ImportCount = 0,
            ExportCount = 0,
            BulkDataStartOffset = 0,
        };
        var truncatedDefects = AssetDiagnostics.CheckSummary("synthetic", truncatedSummary, 100);
        Check("truncated package classified",
            truncatedDefects.Any(defect => defect.Kind == AssetErrorKind.Truncated));
        Console.WriteLine("NEGCORPUS_CASE truncated kind=" +
                          (truncatedDefects.FirstOrDefault()?.Kind.ToString() ?? "none"));

        var badNameSummary = new FPackageFileSummary
        {
            TotalHeaderSize = 100,
            NameCount = 2,
            NameOffset = 95,
            ImportCount = 0,
            ExportCount = 0,
            BulkDataStartOffset = 0,
        };
        var badNameDefects = AssetDiagnostics.CheckSummary("synthetic", badNameSummary, 100);
        Check("bad name map classified",
            badNameDefects.Any(defect => defect.Kind == AssetErrorKind.BadNameMap));
        Console.WriteLine("NEGCORPUS_CASE bad_name_map kind=" +
                          (badNameDefects.FirstOrDefault()?.Kind.ToString() ?? "none"));

        var summary = new FPackageFileSummary
        {
            TotalHeaderSize = 100,
            NameCount = 2,
            NameOffset = 95,
            ImportCount = 0,
            ExportCount = 0,
            BulkDataStartOffset = 101,
        };
        var bulkDefects = AssetDiagnostics.CheckSummary("synthetic", summary, 100);
        Check("missing bulk classified",
            bulkDefects.Any(defect => defect.Kind == AssetErrorKind.MissingBulkData));
        Console.WriteLine("NEGCORPUS_CASE missing_bulk kind=" +
                          (bulkDefects.FirstOrDefault(defect => defect.Kind == AssetErrorKind.MissingBulkData)
                               ?.Kind.ToString() ?? "none"));

        var mismatch = AssetDiagnostics.CheckMaps("synthetic", new PackageMapView
        {
            ImportCount = 1,
            ExportCount = 1,
            ExportClassIndices = { 2 },
            ExportOuterIndices = { 0 },
            ImportOuterIndices = { 0 },
        });
        Check("class mismatch classified",
            mismatch.Any(defect => defect.Kind == AssetErrorKind.ClassMismatch));
        Console.WriteLine("NEGCORPUS_CASE class_mismatch kind=" +
                          (mismatch.FirstOrDefault()?.Kind.ToString() ?? "none"));

        var cycle = AssetDiagnostics.CheckMaps("synthetic", new PackageMapView
        {
            ImportCount = 2,
            ExportCount = 0,
            ImportOuterIndices = { -2, -1 },
        });
        Check("cyclic import classified",
            cycle.Any(defect => defect.Kind == AssetErrorKind.CyclicReference));
        Console.WriteLine("NEGCORPUS_CASE cycle kind=" +
                          (cycle.FirstOrDefault()?.Kind.ToString() ?? "none"));

        var batch = AssetScanBatch.Run(new[] { "good", "truncated", "good2" },
            item => item == "truncated" ? null : item, AssetLoadMode.BestEffort);
        Check("best effort continues", batch is { Succeeded: 2, Failed: 1, Stopped: false });
        Console.WriteLine($"NEGCORPUS_CONTINUE scanned={batch.Scanned} succeeded={batch.Succeeded} " +
                          $"failed={batch.Failed} stopped={batch.Stopped}");
        var strict = AssetScanBatch.Run(new[] { "good", "truncated", "good2" },
            item => item == "truncated" ? throw new EndOfStreamException() : item, AssetLoadMode.Strict);
        Check("strict stops", strict is { Succeeded: 1, Failed: 1, Stopped: true });
        Console.WriteLine($"NEGCORPUS_STRICT scanned={strict.Scanned} succeeded={strict.Succeeded} " +
                          $"failed={strict.Failed} stopped={strict.Stopped}");

        if (realKey != null)
        {
            var keys = new[] { realKey, "ShooterGame/Content/__negative_corpus_missing__.uasset" };
            var scan = MetadataIndex.Scan(provider, keys, false, null, AssetLoadMode.BestEffort);
            Check("catalog scan continues after one failed package",
                scan.Failed == 1 && scan.Errors.Count > 0 && !scan.Stopped);
            Console.WriteLine($"NEGCORPUS_SCAN scanned={scan.Scanned} failed={scan.Failed} " +
                              $"stopped={scan.Stopped} errors={scan.Errors.Count}");
            var strictScan = MetadataIndex.Scan(provider, keys, false, null, AssetLoadMode.Strict);
            Check("catalog strict scan stops", strictScan.Stopped && strictScan.Failed == 1);
            Console.WriteLine($"NEGCORPUS_SCAN_STRICT scanned={strictScan.Scanned} failed={strictScan.Failed} " +
                              $"stopped={strictScan.Stopped} errors={strictScan.Errors.Count}");
        }
        Console.WriteLine($"NEGCORPUS_OK passed={passed} failed={failed}");
        return failed == 0 ? 0 : 1;
    }

    private static int RunSelfTest()
    {
        var passed = 0;
        var failed = 0;
        void Check(string label, bool condition)
        {
            if (condition) { passed++; return; }
            failed++;
            Console.WriteLine("SELFTEST_FAIL " + label);
        }

        Check("class suffix stripped", AssetCatalog.NormalizeObjectPath("/Game/X/X.X_C") == "/Game/X/X.X");
        Check("class suffix absent", AssetCatalog.NormalizeObjectPath("/Game/X/X.X") == "/Game/X/X.X");
        Check("package path normalized",
            AssetIndex.NormalizePackagePath("ShooterGame/Content/Foo/Bar.uasset") == "/Game/Foo/Bar");
        Check("object path normalized",
            AssetIndex.NormalizePackagePath("/Game/Foo/Bar.Bar") == "/Game/Foo/Bar");
        Check("none normalized", AssetIndex.NormalizePackagePath("None") == "");
        Check("map world from asset",
            AssetCatalog.MapWorldFromAssetPath("/Game/Maps/Ascent/Ascent_PrimaryAsset.Ascent_PrimaryAsset") ==
            "/Game/Maps/Ascent/Ascent");
        Check("map world rejects non-map",
            AssetCatalog.MapWorldFromAssetPath("/Game/Maps/Ascent/Ascent.Ascent") == null);
        Check("metadata animation class", MetadataIndex.IsAnimationClass("AnimSequence"));
        Check("metadata rejects non-animation", !MetadataIndex.IsAnimationClass("Texture2D"));
        Check("metadata missing cache", MetadataIndex.TryLoad(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json")) == null);
        var corruptCache = Path.Combine(Path.GetTempPath(), "vp-corrupt-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(corruptCache, "{not json");
        Check("metadata corrupt cache", MetadataIndex.TryLoad(corruptCache) == null);
        var quarantined = Directory.Exists(Path.GetDirectoryName(corruptCache))
            ? Directory.GetFiles(Path.GetDirectoryName(corruptCache)!, Path.GetFileName(corruptCache) + ".corrupt-*")
            : Array.Empty<string>();
        Check("metadata corrupt cache quarantined", quarantined.Length == 1 && !File.Exists(corruptCache));
        foreach (var file in quarantined) try { File.Delete(file); } catch { }
        try { File.Delete(corruptCache); } catch { }

        // Same path and size, different header hash: a touched package must be classified as changed, not reused.
        var oldPrints = new[]
        {
            new MetadataIndex.PackageFingerprint { Path = "/Game/A", Size = 10, HeaderHash = 1 },
            new MetadataIndex.PackageFingerprint { Path = "/Game/B", Size = 20, HeaderHash = 2 },
        };
        var newPrints = new[]
        {
            new MetadataIndex.PackageFingerprint { Path = "/Game/A", Size = 10, HeaderHash = 9 },
            new MetadataIndex.PackageFingerprint { Path = "/Game/C", Size = 30, HeaderHash = 3 },
        };
        var changes = MetadataIndex.CompareFingerprints(oldPrints, newPrints);
        Check("fingerprint same-size header change", changes.Changed == 1);
        Check("fingerprint added", changes.Added == 1);
        Check("fingerprint deleted", changes.Deleted == 1);
        var sizeOnly = MetadataIndex.CompareFingerprints(oldPrints, newPrints, false);
        Check("fingerprint size-only skips header hash", sizeOnly.Changed == 0);
        Check("cache age text", MetadataIndex.AgeText(DateTime.UtcNow.AddMinutes(-5)).EndsWith("m old"));
        var fpDir = Path.Combine(Path.GetTempPath(), "vp-fp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fpDir);
        var fpPath = MetadataIndex.FingerprintPathFor(Path.Combine(fpDir, "index.json"));
        MetadataIndex.WriteFingerprints(fpPath, newPrints.ToList());
        var fpLoaded = MetadataIndex.TryLoadFingerprints(fpPath);
        Check("fingerprint sidecar round-trip",
            fpLoaded is { Count: 2 } && fpLoaded[0].Path == "/Game/A" && fpLoaded[0].HeaderHash == 9);
        try { Directory.Delete(fpDir, true); } catch { }

        var unsafeName = ExportManifest.SafeName("A/B:C*D?E");
        Check("safe file name", unsafeName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
        var meleeFilter = AnimationFilterOption.Parse("weapon|Equippables/Melee/|Knife");
        Check("melee filter fp/tp/eq", meleeFilter is { } mf &&
            mf.Prefixes.Contains("FP_") && mf.Prefixes.Contains("TP_") && mf.Prefixes.Contains("EQ_"));
        var abilityFilter = AnimationFilterOption.Parse("ability|Characters/Wushu/S0/Ability_E/|Jett Tailwind");
        Check("ability filter fp/tp/ab", abilityFilter is { } af &&
            af.Prefixes.Contains("FP_") && af.Prefixes.Contains("TP_") && af.Prefixes.Contains("AB_"));
        Check("agent slot Ability1 -> Q", AgentCatalog.SlotKey("Ability1") == "Q");
        Check("agent slot Grenade -> C", AgentCatalog.SlotKey("Grenade") == "C");
        Check("agent slot Passive -> P", AgentCatalog.SlotKey("Passive") == "P");
        Check("ability uid class wins alias",
            AgentCatalog.UiDataAssetName("UIData_Breach_4_FusionBlast_C", "UIData_Breach_Q_Flash_C_0") ==
            "UIData_Breach_4_FusionBlast");
        Check("ability uid alias fallback",
            AgentCatalog.UiDataAssetName("", "UIData_Breach_Q_Flash_C_0") == "UIData_Breach_Q_Flash");

        var manifest = new ExportManifest
        {
            Destination = "unreal",
            Name = "Selftest",
            AssetType = "Weapon",
            SourceAsset = "/Game/Selftest",
        };
        manifest.Parts.Add(new ExportManifest.ManifestPart { MeshName = "Mesh", SourceMeshPath = "/Game/Mesh" });
        var report = manifest.BuildReport();
        Check("fidelity coverage", report.Contains("## Coverage", StringComparison.Ordinal));
        Check("fidelity approximations", report.Contains("Known approximations", StringComparison.Ordinal));
        Check("fidelity source", report.Contains("/Game/Selftest", StringComparison.Ordinal));
        var existingFile = Path.Combine(Path.GetTempPath(), "vp-manifest-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(existingFile, "manifest");
        var missingFile = existingFile + ".missing";
        var checksManifest = new ExportManifest();
        checksManifest.Files["existing"] = new List<string> { existingFile };
        checksManifest.Files["missing"] = new List<string> { missingFile };
        var fileChecks = checksManifest.ValidateFiles();
        Check("manifest file check existing", fileChecks.Any(check => check.Path == existingFile && check.Exists &&
                                                                      check.Bytes == 8 && check.Sha256.Length == 64));
        Check("manifest file check missing", fileChecks.Any(check => check.Path == missingFile && !check.Exists));
        try { File.Delete(existingFile); } catch { }

        var weaponData = new ExportData
        {
            Name = "Weapon",
            Type = "Weapon",
            WeaponLevel = 2,
            WeaponChroma = "/Game/Chroma.Chroma_C",
        };
        var weaponManifest = ExportManifest.From(weaponData, "blender", "/Game/Skin");
        Check("weapon level traceable", weaponManifest.SelectedWeaponLevel == 2);
        Check("weapon chroma traceable", weaponManifest.SelectedWeaponChroma == "/Game/Chroma.Chroma_C");
        var provenanceData = new ExportData
        {
            Name = "Provenance",
            Type = "Weapon",
            Parts =
            {
                new ExportPart
                {
                    MeshName = "Mesh",
                    MeshPath = "/Game/Mesh.Mesh",
                    Materials =
                    {
                        new ExportMaterial
                        {
                            MaterialName = "Mat",
                            MaterialPath = "/Game/Mat.Mat",
                            Textures = { new TextureParameter("Albedo", "/Game/Tex.Tex") },
                        },
                    },
                },
            },
        };
        var provenance = ExportManifest.From(provenanceData, "unreal", "/Game/Source.Source");
        Check("manifest provenance source", provenance.SourceAsset == "/Game/Source.Source");
        Check("manifest provenance mesh",
            provenance.Parts.Count == 1 && provenance.Parts[0].SourceMeshPath == "/Game/Mesh.Mesh");
        Check("manifest provenance material",
            provenance.Parts[0].Materials.Count == 1 &&
            provenance.Parts[0].Materials[0].SourceMaterialPath == "/Game/Mat.Mat");
        Check("manifest provenance texture",
            provenance.Parts[0].Materials[0].Textures.Count == 1 &&
            provenance.Parts[0].Materials[0].Textures[0].SourcePath == "/Game/Tex.Tex");
        var detailText = WeaponDetailCatalog.Describe(
            new WeaponDetailCatalog.LevelDetail
            {
                Index = 3,
                BulletMesh = "/Game/Bullet.Bullet",
                EffectOverrides =
                {
                    new WeaponDetailCatalog.Override
                    {
                        Property = "/Game/Base.Base_C",
                        Path = "/Game/Hellfire.Hellfire_C",
                    },
                },
            },
            new WeaponDetailCatalog.ChromaDetail
            {
                Index = 0,
                AttachmentOverrides =
                {
                    new WeaponDetailCatalog.Override
                    {
                        Property = "/Game/RedDot.RedDot_C",
                        Path = "/Game/RedDot_V1.RedDot_V1_C",
                    },
                },
            });
        Check("weapon detail level", detailText.Contains("Lv4", StringComparison.Ordinal));
        Check("weapon detail effect", detailText.Contains("effects 1", StringComparison.Ordinal));
        Check("weapon detail chroma", detailText.Contains("attachments 1", StringComparison.Ordinal));
        var buddyInfo = new ExportData.CollectibleInfo
        {
            Animation = "/Game/Idle.Idle",
            IdleFx = "/Game/IdleFx.IdleFx",
            FireFx = "/Game/FireFx.FireFx",
        };
        var buddyManifest = ExportManifest.From(new ExportData
        {
            Name = "Buddy",
            Type = "GunBuddy",
            Collectible = buddyInfo,
        }, "blender");
        Check("buddy manifest animation", buddyManifest.Collectible?.Animation == "/Game/Idle.Idle");
        Check("buddy describe",
            CollectibleCatalog.Describe(new CollectibleCatalog.BuddyEntry
            {
                Animation = "/Game/Idle.Idle",
                IdleFx = "/Game/IdleFx.IdleFx",
            }).Contains("idle", StringComparison.Ordinal));
        Check("flex describe",
            CollectibleCatalog.Describe(new CollectibleCatalog.FlexEntry
            {
                Maps = new Dictionary<string, int> { ["CharacterAnims1P"] = 2 },
                MapSlots = new List<string> { "a|b", "a|c" },
                FolderAnimations = 18,
                InspectFx = "/Game/FXC.FXC",
            }).Contains("maps 1 (2 slots)", StringComparison.Ordinal));
        var mapText = MapCatalog.Describe(new MapCatalog.MapEntry
        {
            Description = "A/B Sites",
            Coordinates = "45N",
            Sublevels = 43,
            BuiltData = 40,
            Ubulk = 25,
        });
        Check("map describe sublevels", mapText.Contains("43 sublevels", StringComparison.Ordinal));
        Check("map describe built data", mapText.Contains("40 BuiltData", StringComparison.Ordinal));
        var setJson = BlenderService.SceneMessageJson("Selftest", new List<object>(),
            new List<object>
            {
                new
                {
                    Name = "Equip",
                    Actions = new Dictionary<string, string> { ["gun"] = "GN_Core_AK_S0_Equip" },
                },
            });
        Check("scene action sets payload",
            setJson.Contains("\"Sets\"", StringComparison.Ordinal) &&
            setJson.Contains("GN_Core_AK_S0_Equip", StringComparison.Ordinal));
        Check("update digest required",
            !UpdateService.HasRequiredDigest(new UpdateService.Asset("ValorantPorting.exe", "u", null)) &&
            !UpdateService.HasRequiredDigest(new UpdateService.Asset("ValorantPorting.exe", "u", "abc")) &&
            UpdateService.HasRequiredDigest(new UpdateService.Asset("ValorantPorting.exe", "u",
                new string('a', 64))));
        var importsBefore = BlenderService.ImportedCount;
        BlenderService.AcceptReceipt("{\"MessageId\":\"selftest\",\"Status\":\"imported\",\"Detail\":\"ok\"}");
        Check("blender receipt imported",
            BlenderService.LastReceipt is { Status: "imported", MessageId: "selftest" } &&
            BlenderService.ImportedCount == importsBefore + 1);
        var tempFolder = Path.GetDirectoryName(BlenderService.SessionTokenFile)!;
        Directory.CreateDirectory(tempFolder);
        for (var i = 0; i < 20; i++)
            File.WriteAllText(Path.Combine(tempFolder, $"message-selftest-{i}.json"), "{}");
        var removedTemp = BlenderService.CleanupTempFiles(TimeSpan.Zero);
        Check("temp cleanup 20 files", removedTemp >= 20 &&
            !Directory.EnumerateFiles(tempFolder, "message-selftest-*.json").Any());
        var evidenceItem = new AnimationItem("ShooterGame/Content/Test/Anims/Clip", "Clip");
        evidenceItem.SetPairingEvidence("montage anim track");
        Check("animation pairing evidence", evidenceItem.Details.Contains("montage anim track", StringComparison.Ordinal));
        var pairNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "GN_Core_AK_S0_Reload",
            "GNTP_Core_AK_S0_Reload",
        };
        Check("gun pair exact", AnimationPairs.ResolveGunClip("FP_Core_AK_S0_Reload", pairNames) == "GN_Core_AK_S0_Reload");
        Check("gun pair base S0",
            AnimationPairs.ResolveGunClip("FP_Core_AK_Afterglow_Reload_Montage", pairNames) == "GN_Core_AK_S0_Reload");
        Check("one-shot detection", AnimationPairs.IsOneShot("FP_Core_AK_S0_Reload"));
        var oneShotItem = new AnimationItem("ShooterGame/Content/Test/Anims/FP_Core_AK_S0_Reload", "FP_Core_AK_S0_Reload");
        AnimationPairs.LabelPairs(new List<AnimationItem> { oneShotItem });
        Check("one-shot unresolved labeled",
            oneShotItem.Details.Contains("gun pair: none (name)", StringComparison.Ordinal));
        Check("attachment display name",
            AttachmentCatalog.DisplayName(
                "/Game/Equippables/Guns/Rifles/AK/Attachments/Reflex/RedDot/Attachment_AK_ReflexPrimaryAsset.Attachment_AK_ReflexPrimaryAsset_C") ==
            "Attachment_AK_Reflex");
        Check("attachment socket",
            AttachmentCatalog.SocketLabel(
                "/Game/Equippables/Guns/_Core/Attachments/Sockets/AttachmentSocket_ReflexPrimaryAsset.AttachmentSocket_ReflexPrimaryAsset_C") ==
            "Reflex");
        Check("attachment describe",
            AttachmentCatalog.Describe(new AttachmentCatalog.AttachmentEntry
            {
                Socket = "Reflex",
                Gun = "AK",
                Animations = 2,
            }).Contains("Reflex · AK · 2 anim", StringComparison.Ordinal));

        // SEC-06 negative corpus: every defect is classified with package/stage/kind, and best-effort keeps scanning.
        var validSummary = new FPackageFileSummary
        {
            TotalHeaderSize = 100,
            NameCount = 1,
            NameOffset = 50,
            ImportCount = 1,
            ImportOffset = 80,
            ExportCount = 1,
            ExportOffset = 90,
            BulkDataStartOffset = 100,
        };
        Check("diagnostics valid summary", AssetDiagnostics.CheckSummary("pkg", validSummary, 200).Count == 0);
        var truncatedSummary = new FPackageFileSummary
        {
            TotalHeaderSize = 201, NameCount = 1, NameOffset = 50,
            ImportCount = 0, ExportCount = 0, BulkDataStartOffset = 0,
        };
        Check("diagnostics truncated",
            AssetDiagnostics.CheckSummary("pkg", truncatedSummary, 200)
                .Any(error => error.Kind == AssetErrorKind.Truncated));
        var badNameSummary = new FPackageFileSummary
        {
            TotalHeaderSize = 100, NameCount = 2, NameOffset = 195,
            ImportCount = 0, ExportCount = 0, BulkDataStartOffset = 100,
        };
        Check("diagnostics bad name map",
            AssetDiagnostics.CheckSummary("pkg", badNameSummary, 200)
                .Any(error => error.Kind == AssetErrorKind.BadNameMap));
        var bulkSummary = new FPackageFileSummary
        {
            TotalHeaderSize = 100, NameCount = 1, NameOffset = 50,
            ImportCount = 0, ExportCount = 0, BulkDataStartOffset = 201,
        };
        Check("diagnostics missing bulk",
            AssetDiagnostics.CheckSummary("pkg", bulkSummary, 200)
                .Any(error => error.Kind == AssetErrorKind.MissingBulkData));
        var mismatchView = new PackageMapView
        {
            ImportCount = 1,
            ExportCount = 1,
            ExportClassIndices = { 2 },
            ExportOuterIndices = { 0 },
            ImportOuterIndices = { 0 },
        };
        Check("diagnostics class mismatch",
            AssetDiagnostics.CheckMaps("pkg", mismatchView)
                .Any(error => error.Kind == AssetErrorKind.ClassMismatch));
        var cycleView = new PackageMapView
        {
            ImportCount = 2,
            ExportCount = 0,
            ImportOuterIndices = { -2, -1 },
        };
        Check("diagnostics cyclic imports",
            AssetDiagnostics.CheckMaps("pkg", cycleView)
                .Any(error => error.Kind == AssetErrorKind.CyclicReference));
        Check("diagnostics classify name stage",
            AssetDiagnostics.Classify("pkg", "Obj", "Cls", AssetErrorStage.NameMap,
                new EndOfStreamException()).Kind == AssetErrorKind.BadNameMap);
        Check("diagnostics classify object",
            AssetDiagnostics.Classify("pkg", "", "", AssetErrorStage.PackageHeader,
                new AssetObjectException("Mesh", "SkeletalMesh", AssetErrorStage.ExportMap,
                    new InvalidCastException("class mismatch"))) is { Object: "Mesh", ClassName: "SkeletalMesh",
                Stage: AssetErrorStage.ExportMap, Kind: AssetErrorKind.ClassMismatch });
        var batch = AssetScanBatch.Run(new[] { "good", "truncated", "good2" },
            key => key == "truncated" ? null : key, AssetLoadMode.BestEffort);
        Check("negative corpus continues", batch is { Scanned: 3, Succeeded: 2, Failed: 1, Stopped: false } &&
                                            batch.Errors.Count == 1);
        var strictBatch = AssetScanBatch.Run(new[] { "good", "truncated", "good2" },
            key => key == "truncated" ? throw new EndOfStreamException() : key, AssetLoadMode.Strict);
        Check("negative corpus strict stops", strictBatch is { Scanned: 1, Succeeded: 1, Failed: 1, Stopped: true } &&
                                               strictBatch.Errors[0].Kind == AssetErrorKind.Truncated);

        // Local-only mappings: an online VALORANT_<version>.usmap is removed, the UsmapGen local file is kept.
        var mappingDir = Path.Combine(Path.GetTempPath(), "vp-mappings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(mappingDir);
        var localMapping = Path.Combine(mappingDir, "VALORANT_local_selftest.usmap");
        var onlineMapping = Path.Combine(mappingDir, "VALORANT_13.11_br.usmap");
        File.WriteAllText(localMapping, "local");
        File.WriteAllText(onlineMapping, "online");
        var removedMappings = GameMappings.StripOnlineMappings(mappingDir);
        Check("mapping strip online", removedMappings == 1 && File.Exists(localMapping) &&
                                      !File.Exists(onlineMapping));
        try { Directory.Delete(mappingDir, true); } catch { }

        // SEC-01: the vendored conversion writes the landscape heightmap PNG itself (no ImageSharp).
        var heightmap = new CUE4Parse_Conversion.Dto.LandscapeHeightmap(2, 2);
        heightmap.Data[0] = 0;
        heightmap.Data[1] = 0x1234;
        heightmap.Data[2] = 0xFFFF;
        heightmap.Data[3] = 0x8000;
        var png = CUE4Parse_Conversion.Formats.Png.Gray16Png.Encode(heightmap);
        Check("gray16 png signature", png.Length > 33 && png[0] == 0x89 && png[1] == 0x50 &&
                                     png[2] == 0x4E && png[3] == 0x47);
        Check("gray16 png dimensions", png.Length > 24 &&
                                      System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)) == 2 &&
                                      System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)) == 2 &&
                                      png[24] == 16 && png[25] == 0);

        Console.WriteLine("SELFTEST passed=" + passed + " failed=" + failed);
        return failed == 0 ? 0 : 1;
    }

    private sealed class GraphNode
    {
        public string Path;
        public int Exports;
        public int Imports;
        public int Assets;
        public int SoftPaths;
        public Dictionary<string, int> Classes = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class GraphEdge
    {
        public string Source;
        public string Target;
        public string Kind;
        public string ClassName;
        public string ObjectName;
    }
}




