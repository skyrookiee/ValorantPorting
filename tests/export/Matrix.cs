using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Objects.Engine;
using Newtonsoft.Json;
using ValorantPorting;
using ValorantPorting.AppUtils;
using ValorantPorting.Export;
using ValorantPorting.Export.Blender;
using ValorantPorting.Services;
using ValorantPorting.ViewModels;
using ValorantPorting.Views.Controls;

internal static class MatrixExport
{
    private const string Assets = @"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\Assets";
    private const string OutDir = @"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix";

    private const string TpPsa = @"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\Assets\ShooterGame\Content\Characters\_Core\3P\Anims\TP_Core_Idle_LB.psa";
    private const string TpUpperPsa = @"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\Assets\ShooterGame\Content\Equippables\Guns\Rifles\AK\S0\3P\Anims\TP_Core_AK_S0_IdlePose_UB.psa";
    private const string FpPsa = @"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\Assets\ShooterGame\Content\Equippables\Guns\Rifles\AK\S0\1P\Anims\FP_Core_AK_S0_IdlePose.psa";

    private record Pair(string Name, string AgentPackage, string AgentClass, string GunPackage, string GunClass,
        string ChromaPackage, string ChromaClass, int Level = 4, string Weapon = "AK");

    private static readonly Pair[] Pairs =
    {
        new("Jett_VandalGold", "ShooterGame/Content/Characters/Wushu/Wushu_PrimaryAsset", "Wushu_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset", "AK_Hellfire_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/Chromas/v3/AK_Hellfire_v3_PrimaryAsset", "AK_Hellfire_v3_PrimaryAsset_C", 4, "AK"),
        new("Raze_PhantomHellfire", "ShooterGame/Content/Characters/Clay/Clay_PrimaryAsset", "Clay_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Rifles/Carbine/Hellfire/Carbine_Hellfire_PrimaryAsset", "Carbine_Hellfire_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Rifles/Carbine/Hellfire/Chromas/v3/Carbine_Hellfire_v3_PrimaryAsset", "Carbine_Hellfire_v3_PrimaryAsset_C", 4, "Carbine"),
        new("Kayo_SheriffAntares", "ShooterGame/Content/Characters/Grenadier/Grenadier_PrimaryAsset", "Grenadier_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Sidearms/Revolver/Antares2/Revolver_Antares2_PrimaryAsset", "Revolver_Antares2_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Sidearms/Revolver/Antares2/Chromas/v3/Revolver_Antares2_v3_PrimaryAsset", "Revolver_Antares2_v3_PrimaryAsset_C", 4, "Revolver"),
        new("Tejo_OperatorDragon", "ShooterGame/Content/Characters/Cashew/Cashew_PrimaryAsset", "Cashew_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/SniperRifles/Boltsniper/Dragon/BoltSniper_Dragon_PrimaryAsset", "BoltSniper_Dragon_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/SniperRifles/Boltsniper/Dragon/Chromas/Red/BoltSniper_Dragon_Red_PrimaryAsset", "BoltSniper_Dragon_Red_PrimaryAsset_C", 4, "Boltsniper"),
        new("Tejo_JudgeCyberknight", "ShooterGame/Content/Characters/Cashew/Cashew_PrimaryAsset", "Cashew_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Shotguns/AutoShotgun/Cyberknight/AutoShotgun_Cyberknight_PrimaryAsset", "AutoShotgun_Cyberknight_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Shotguns/AutoShotgun/Cyberknight/Chromas/v3/AutoShotgun_Cyberknight_v3_PrimaryAsset", "AutoShotgun_Cyberknight_v3_PrimaryAsset_C", 4, "AutoShotgun"),
        new("Tejo_SpectreAcrylic", "ShooterGame/Content/Characters/Cashew/Cashew_PrimaryAsset", "Cashew_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/SubMachineGuns/MP5/Acrylic/MP5_Acrylic_PrimaryAsset", "MP5_Acrylic_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/SubMachineGuns/MP5/Acrylic/Chromas/v3/MP5_Acrylic_v3_PrimaryAsset", "MP5_Acrylic_v3_PrimaryAsset_C", 4, "MP5"),
        new("Tejo_AresAlienL1", "ShooterGame/Content/Characters/Cashew/Cashew_PrimaryAsset", "Cashew_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/HvyMachineGuns/HMG/Alien/HMG_Alien_PrimaryAsset", "HMG_Alien_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/HvyMachineGuns/HMG/Alien/Chromas/Standard/HMG_Alien_Standard_PrimaryAsset", "HMG_Alien_Standard_PrimaryAsset_C", 1, "HMG"),
        new("Brimstone_VandalGold", "ShooterGame/Content/Characters/Sarge/Sarge_PrimaryAsset", "Sarge_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset", "AK_Hellfire_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/Chromas/v3/AK_Hellfire_v3_PrimaryAsset", "AK_Hellfire_v3_PrimaryAsset_C", 4, "AK"),
        new("Jett_VandalV1L2", "ShooterGame/Content/Characters/Wushu/Wushu_PrimaryAsset", "Wushu_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset", "AK_Hellfire_PrimaryAsset_C",
            "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/Chromas/v1/AK_Hellfire_v1_PrimaryAsset", "AK_Hellfire_v1_PrimaryAsset_C", 2, "AK"),
    };

    private static UBlueprintGeneratedClass LoadClass(CUE4Parse.FileProvider.AbstractFileProvider provider, string package, string name)
        => provider.LoadPackageObject<UBlueprintGeneratedClass>(package + "." + name);

    private static UObject LoadPrimary(CUE4Parse.FileProvider.AbstractFileProvider provider, string package, string name)
        => LoadClass(provider, package, name)?.ClassDefaultObject.Load();

    public static async Task<int> RunSpecial(CUE4ParseViewModel vm)
    {
        var provider = vm.Provider;
        var assets = Assets;
        var outDir = OutDir;
        var tpUpperIdle = TpUpperPsa;
        var tpLowerIdle = TpPsa;
        Directory.CreateDirectory(outDir);

        var tejo = LoadPrimary(provider, "ShooterGame/Content/Characters/Cashew/Cashew_PrimaryAsset", "Cashew_PrimaryAsset_C");
        var tejoCharacter = tejo.GetOrDefault<UObject>("Character");
        var tejoCharacterAsset = tejoCharacter is UBlueprintGeneratedClass tejoCharacterClass
            ? tejoCharacterClass.ClassDefaultObject.Load()
            : tejoCharacter;
        var agentData = await ExportData.Create(tejoCharacterAsset, EAssetType.Character, tejo,
            new ExportChoices(null, ECharacterModels.FirstPerson | ECharacterModels.ThirdPerson), tejo);
        agentData.Name = "Tejo Matrix Agent";
        Console.WriteLine("SPECIAL_AGENT_PARTS " + agentData.Parts.Count);

        var melee = LoadPrimary(provider, "ShooterGame/Content/Equippables/Melee/Afterglow2/Melee_Afterglow2_PrimaryAsset", "Melee_Afterglow2_PrimaryAsset_C");
        var meleeChroma = LoadClass(provider, "ShooterGame/Content/Equippables/Melee/Afterglow2/Chromas/v3/Melee_Afterglow2_v3_PrimaryAsset", "Melee_Afterglow2_v3_PrimaryAsset_C");
        var meleeData = await ExportData.Create(melee, EAssetType.Weapon, meleeChroma,
            new ExportChoices(4, ECharacterModels.All), melee);
        meleeData.Name = "Melee Afterglow2 v3";

        var vand = LoadPrimary(provider, "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset", "AK_Hellfire_PrimaryAsset_C");
        var gold = LoadClass(provider, "ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/Chromas/v3/AK_Hellfire_v3_PrimaryAsset", "AK_Hellfire_v3_PrimaryAsset_C");
        var vandalData = await ExportData.Create(vand, EAssetType.Weapon, gold,
            new ExportChoices(4, ECharacterModels.All), vand);
        vandalData.Name = "Vandal Gold for Buddy";

        var buddyBase = LoadPrimary(provider, "ShooterGame/Content/Equippables/Buddies/809/GunBuddy_809_PrimaryAsset", "GunBuddy_809_PrimaryAsset_C");
        var buddyLv1 = LoadPrimary(provider, "ShooterGame/Content/Equippables/Buddies/809/GunBuddy_809_Lv1_PrimaryAsset", "GunBuddy_809_Lv1_PrimaryAsset_C");
        foreach (var candidate in new[] { buddyBase, buddyLv1 })
        {
            if (candidate == null) continue;
            Console.WriteLine("BUDDY_PROPS " + candidate.Name + " " + string.Join(",", candidate.Properties.Select(p => p.Name.Text)));
            foreach (var key in new[] { "Charm", "EquippableCharm", "CharmAttachment", "CharmLevel" })
            {
                var value = candidate.GetOrDefault<UObject>(key);
                Console.WriteLine("BUDDY_PROP " + key + " " + (value?.Name ?? "null") + " " + (value?.ExportType ?? "null"));
                if (value is UBlueprintGeneratedClass valueClass)
                {
                    var valueCdo = valueClass.ClassDefaultObject.Load();
                    Console.WriteLine("  BUDDY_CDO " + string.Join(",", valueCdo.Properties.Select(p => p.Name.Text)));
                }
            }
        }
        foreach (var export in provider.LoadPackageObjects("ShooterGame/Content/Equippables/Buddies/809/Gunbuddy_Attachment_809"))
            Console.WriteLine("BUDDY_ATTACHMENT_EXPORT " + export.Name + " " + export.ExportType);
        var charmAttachmentClass = buddyLv1?.GetOrDefault<UObject>("CharmAttachment") as UBlueprintGeneratedClass;
        if (charmAttachmentClass != null)
        {
            var attachmentCdo = charmAttachmentClass.ClassDefaultObject.Load();
            var attachmentCharm = attachmentCdo.GetOrDefault<UObject>("Charm");
            Console.WriteLine("BUDDY_ATTACHMENT_CHARM " + (attachmentCharm?.Name ?? "null") + " " + (attachmentCharm?.ExportType ?? "null"));
        }
        var buddy = buddyLv1 ?? buddyBase;
        var buddyData = await ExportData.Create(buddy, EAssetType.GunBuddy, buddy, null, buddy);
        buddyData.Name = "GunBuddy 809";
        Console.WriteLine("SPECIAL_BUDDY_PARTS " + buddyData.Parts.Count);

        static Dictionary<string, object> ModelStep(object data, string socket, string target) => new()
        {
            ["AssetsRoot"] = Assets,
            ["Data"] = data,
            ["Settings"] = new BlenderExportSettings
            {
                ReorientBones = data is ValorantPorting.Export.ExportData { Type: "Character" },
                SceneRole = "gun",
                SceneTarget = target,
                AnimationFilterKey = socket,
            },
        };

        Dictionary<string, object> IdleStep(string target) => target == "agent:FP"
            ? new Dictionary<string, object>
            {
                ["AssetsRoot"] = Assets,
                ["Data"] = new Dictionary<string, object>
                {
                    ["Name"] = "FP Core AK Idle", ["Type"] = "Animation", ["AnimationPath"] = FpPsa,
                    ["Repeat"] = 1, ["Mode"] = "Replace",
                },
                ["Settings"] = new Dictionary<string, object> { ["SceneTarget"] = target },
            }
            : new Dictionary<string, object>
            {
                ["AssetsRoot"] = Assets,
                ["Data"] = new Dictionary<string, object>
                {
                    ["Name"] = "TP Core AK Idle", ["Type"] = "Animation", ["AnimationPath"] = tpLowerIdle,
                    ["UpperAnimationPath"] = tpUpperIdle, ["Repeat"] = 1, ["Mode"] = "Replace",
                },
                ["Settings"] = new Dictionary<string, object> { ["SceneTarget"] = target },
            };

        foreach (var view in new[] { ("tp", "agent:TP"), ("fp", "agent:FP") })
        {
            var steps = new List<object>
            {
                new Dictionary<string, object> { ["AssetsRoot"] = assets, ["Data"] = agentData,
                    ["Settings"] = new BlenderExportSettings { ReorientBones = true, FirstPersonCamera = view.Item1 == "fp",
                        SceneRole = "agent", AnimationFilterKey = "agent|Characters/Cashew/|Cashew" } },
                ModelStep(meleeData, "melee", view.Item2),
                IdleStep(view.Item2),
            };
            var scene = new Dictionary<string, object>
            {
                ["AssetsRoot"] = assets,
                ["Data"] = new Dictionary<string, object> { ["Name"] = "Melee Afterglow2 " + view.Item1.ToUpperInvariant(),
                    ["Type"] = "Scene", ["Steps"] = steps },
            };
            File.WriteAllText(Path.Combine(outDir, "Melee_Afterglow2_" + view.Item1 + ".json"),
                JsonConvert.SerializeObject(scene, Formatting.Indented));
        }

        var buddySteps = new List<object>
        {
            new Dictionary<string, object> { ["AssetsRoot"] = assets, ["Data"] = agentData,
                ["Settings"] = new BlenderExportSettings { ReorientBones = true, SceneRole = "agent",
                    AnimationFilterKey = "agent|Characters/Cashew/|Cashew" } },
            new Dictionary<string, object> { ["AssetsRoot"] = assets, ["Data"] = vandalData,
                ["Settings"] = new BlenderExportSettings { ReorientBones = false, SceneRole = "gun",
                    SceneTarget = "agent:TP", AnimationFilterKey = "weapon|Equippables/Guns/Rifles/AK/|Primordium Vandal" } },
            new Dictionary<string, object> { ["AssetsRoot"] = assets, ["Data"] = buddyData,
                ["Settings"] = new BlenderExportSettings { ReorientBones = false, SceneRole = "ability", SceneTarget = "gun" } },
            IdleStep("agent:TP"),
        };
        var buddyScene = new Dictionary<string, object>
        {
            ["AssetsRoot"] = assets,
            ["Data"] = new Dictionary<string, object> { ["Name"] = "Tejo Vandal Buddy 809", ["Type"] = "Scene",
                ["Steps"] = buddySteps },
        };
        File.WriteAllText(Path.Combine(outDir, "Buddy_809_tp.json"), JsonConvert.SerializeObject(buddyScene, Formatting.Indented));
        Console.WriteLine("SPECIAL_WROTE melee and buddy scenes");
        return 0;
    }

    // Every weapon family has its own 1P idle/pose and 3P upper-body idle; using the AK clips for all of them is
    // what made the old matrix measure a hand that was authored for another gun. Find and export the family's own
    // clips by name, falling back to the shared AK idle only if the package is absent.
    private static async Task<string?> ExportIdle(CUE4Parse.FileProvider.AbstractFileProvider provider, string name)
    {
        var file = provider.Files.Keys.FirstOrDefault(k =>
            k.EndsWith("/" + name + ".uasset", StringComparison.OrdinalIgnoreCase));
        if (file is null) return null;
        var package = file[..^".uasset".Length];
        var item = new AnimationItem(package, name);
        return await Task.Run(() => AnimationExport.ExportPsa(item));
    }

    public static async Task<int> Run(CUE4ParseViewModel vm)
    {
        Directory.CreateDirectory(OutDir);
        var provider = vm.Provider;
        foreach (var pair in Pairs)
        {
            Console.WriteLine("PAIR " + pair.Name);
            var agentAsset = LoadPrimary(provider, pair.AgentPackage, pair.AgentClass);
            var gunAsset = LoadPrimary(provider, pair.GunPackage, pair.GunClass);
            var chroma = LoadClass(provider, pair.ChromaPackage, pair.ChromaClass);
            if (agentAsset == null || gunAsset == null || chroma == null)
            {
                Console.WriteLine("MISSING " + pair.Name + " agent=" + (agentAsset != null) + " gun=" + (gunAsset != null) + " chroma=" + (chroma != null));
                continue;
            }

            Console.WriteLine("AGENT_DEBUG " + agentAsset.Name + " props=" + agentAsset.Properties.Count);
            Console.WriteLine("  PROPS " + string.Join(",", agentAsset.Properties.Select(p => p.Name.Text)));
            var characterObject = agentAsset.GetOrDefault<UObject>("Character");
            Console.WriteLine("  CHARACTER " + (characterObject?.Name ?? "null") + " :: " + (characterObject?.ExportType ?? "null"));
            var characterAsset = characterObject is UBlueprintGeneratedClass characterClass
                ? characterClass.ClassDefaultObject.Load()
                : characterObject;
            if (characterAsset != null)
                Console.WriteLine("  CHARACTER_PROPS " + string.Join(",", characterAsset.Properties.Select(p => p.Name.Text)));
            if (characterAsset == null)
            {
                Console.WriteLine("MISSING_CHARACTER " + pair.Name);
                continue;
            }
            var agentData = await ExportData.Create(characterAsset, EAssetType.Character, agentAsset,
                new ExportChoices(null, ECharacterModels.FirstPerson | ECharacterModels.ThirdPerson), agentAsset);
            var gunData = await ExportData.Create(gunAsset, EAssetType.Weapon, chroma,
                new ExportChoices(pair.Level, ECharacterModels.All), gunAsset);
            agentData.Name = pair.Name + " Agent";
            gunData.Name = pair.Name + " Gun";
            var fpIdle = await ExportIdle(provider, $"FP_Core_{pair.Weapon}_S0_IdlePose") ?? FpPsa;
            var tpUpperIdle = await ExportIdle(provider, $"TP_Core_{pair.Weapon}_S0_IdlePose_UB") ?? TpUpperPsa;
            var tpLowerIdle = await ExportIdle(provider, "TP_Core_Idle_LB") ?? TpPsa;
            Console.WriteLine("EXPORTED " + pair.Name + " agentParts=" + agentData.Parts.Count + " gunParts=" + gunData.Parts.Count +
                              " idles=" + pair.Weapon);

            foreach (var view in new[] { ("tp", "agent:TP", false), ("fp", "agent:FP", true) })
            {
                var steps = new List<object>();
                steps.Add(new Dictionary<string, object>
                {
                    ["AssetsRoot"] = Assets,
                    ["Data"] = agentData,
                    ["Settings"] = new BlenderExportSettings
                    {
                        ReorientBones = true,
                        FirstPersonCamera = view.Item3,
                        SceneRole = "agent",
                        AnimationFilterKey = "agent|Characters/" + pair.AgentPackage.Split('/')[3] + "/|" + pair.AgentPackage.Split('/')[3],
                    },
                });
                steps.Add(new Dictionary<string, object>
                {
                    ["AssetsRoot"] = Assets,
                    ["Data"] = gunData,
                    ["Settings"] = new BlenderExportSettings
                    {
                        ReorientBones = false,
                        SceneRole = "gun",
                        SceneTarget = view.Item2,
                    },
                });
                if (view.Item1 == "tp")
                {
                    steps.Add(new Dictionary<string, object>
                    {
                        ["AssetsRoot"] = Assets,
                        ["Data"] = new Dictionary<string, object>
                        {
                            ["Name"] = "TP Core AK Idle", ["Type"] = "Animation", ["AnimationPath"] = tpLowerIdle,
                            ["UpperAnimationPath"] = tpUpperIdle, ["Repeat"] = 1, ["Mode"] = "Replace",
                        },
                        ["Settings"] = new Dictionary<string, object> { ["SceneTarget"] = "agent:TP" },
                    });
                }
                else
                {
                    steps.Add(new Dictionary<string, object>
                    {
                        ["AssetsRoot"] = Assets,
                        ["Data"] = new Dictionary<string, object>
                        {
                            ["Name"] = "FP Core AK Idle", ["Type"] = "Animation", ["AnimationPath"] = fpIdle,
                            ["Repeat"] = 1, ["Mode"] = "Replace",
                        },
                        ["Settings"] = new Dictionary<string, object> { ["SceneTarget"] = "agent:FP" },
                    });
                }

                var scene = new Dictionary<string, object>
                {
                    ["AssetsRoot"] = Assets,
                    ["Data"] = new Dictionary<string, object>
                    {
                        ["Name"] = pair.Name + " " + view.Item1.ToUpperInvariant(),
                        ["Type"] = "Scene",
                        ["Steps"] = steps,
                    },
                };
                var path = Path.Combine(OutDir, pair.Name + "_" + view.Item1 + ".json");
                File.WriteAllText(path, JsonConvert.SerializeObject(scene, Formatting.Indented));
                Console.WriteLine("WROTE " + path);
            }

            // Phase 5 animated matrix: a real reload with the paired gun track. FP reload pairs with GN; TP UB/LB
            // pairs with GNTP only when Riot authored one (otherwise no gun clip and the gun follows the hands).
            var weapon = pair.Weapon;
            var fpArm = await ExportIdle(provider, $"FP_Core_{weapon}_S0_Reload");
            var gnReload = await ExportIdle(provider, $"GN_Core_{weapon}_S0_Reload");
            if (fpArm != null && gnReload != null)
            {
                var steps = new List<object>
                {
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["Data"] = agentData,
                        ["Settings"] = new BlenderExportSettings { ReorientBones = true, FirstPersonCamera = true,
                            SceneRole = "agent" } },
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["Data"] = gunData,
                        ["Settings"] = new BlenderExportSettings { ReorientBones = false, SceneRole = "gun",
                            SceneTarget = "agent:FP" } },
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["SceneTarget"] = "agent:FP",
                        ["Data"] = new Dictionary<string, object> { ["Name"] = pair.Name + " FP Reload",
                            ["Type"] = "Animation", ["AnimationPath"] = fpArm, ["GunAnimationPath"] = gnReload,
                            ["Repeat"] = 1, ["Mode"] = "Replace" } },
                };
                var scene = new Dictionary<string, object> { ["AssetsRoot"] = Assets,
                    ["Data"] = new Dictionary<string, object> { ["Name"] = pair.Name + " FP Reload", ["Type"] = "Scene", ["Steps"] = steps } };
                var path = Path.Combine(OutDir, pair.Name + "_anim_fp.json");
                File.WriteAllText(path, JsonConvert.SerializeObject(scene, Formatting.Indented));
                Console.WriteLine("WROTE " + path);
            }

            var tpUpper = await ExportIdle(provider, $"TP_Core_{weapon}_S0_Reload_UB");
            var tpLower = await ExportIdle(provider, $"TP_Core_{weapon}_S0_Reload_LB");
            var gntpReload = await ExportIdle(provider, $"GNTP_Core_{weapon}_S0_Reload");
            if (tpUpper != null && tpLower != null)
            {
                var animation = new Dictionary<string, object> { ["Name"] = pair.Name + " TP Reload", ["Type"] = "Animation",
                    ["AnimationPath"] = tpLower, ["UpperAnimationPath"] = tpUpper, ["Repeat"] = 1, ["Mode"] = "Replace" };
                if (gntpReload != null) animation["GunAnimationPath"] = gntpReload;
                var steps = new List<object>
                {
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["Data"] = agentData,
                        ["Settings"] = new BlenderExportSettings { ReorientBones = true, SceneRole = "agent" } },
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["Data"] = gunData,
                        ["Settings"] = new BlenderExportSettings { ReorientBones = false, SceneRole = "gun",
                            SceneTarget = "agent:TP" } },
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["SceneTarget"] = "agent:TP", ["Data"] = animation },
                };
                var scene = new Dictionary<string, object> { ["AssetsRoot"] = Assets,
                    ["Data"] = new Dictionary<string, object> { ["Name"] = pair.Name + " TP Reload", ["Type"] = "Scene", ["Steps"] = steps } };
                var path = Path.Combine(OutDir, pair.Name + "_anim_tp.json");
                File.WriteAllText(path, JsonConvert.SerializeObject(scene, Formatting.Indented));
                Console.WriteLine("WROTE " + path + " gunPair=" + (gntpReload != null));
            }
        }
        return 0;
    }
}
