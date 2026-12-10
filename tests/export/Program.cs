using System;
using System.IO;
using System.Threading.Tasks;
using CUE4Parse.UE4.Assets.Exports;
using Newtonsoft.Json;
using ValorantPorting;
using ValorantPorting.AppUtils;
using ValorantPorting.Export;
using ValorantPorting.Export.Blender;
using ValorantPorting.Services;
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

        var outDir = @"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export";
        Directory.SetCurrentDirectory(outDir);
        Directory.CreateDirectory(Path.Combine(outDir, "Assets"));

        var paks = @"F:\Riot Games\VALORANT\live\ShooterGame\Content\Paks";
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
                        CUE4Parse.UE4.Objects.UObject.FSoftObjectPath path => path.AssetPathName.Text,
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
                                CUE4Parse.UE4.Objects.UObject.FSoftObjectPath path => path.AssetPathName.Text,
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
}




