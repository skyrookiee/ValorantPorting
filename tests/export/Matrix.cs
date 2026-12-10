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

    // Every registered agent with the default Vandal: FP/TP idle and reload, so the visual matrix covers the whole
    // agent roster instead of the five hand-picked pairs.
    public static async Task<int> RunAgents(CUE4ParseViewModel vm)
    {
        Directory.CreateDirectory(OutDir);
        var provider = vm.Provider;
        var agentPaths = AssetCatalog.Characters(vm.AssetDataBuffers);
        var vandalPath = AssetCatalog.WeaponSkins(vm.AssetDataBuffers)
            .FirstOrDefault(p => p.Contains("/AK/Standard/AssaultRifle_AK_Standard_PrimaryAsset", StringComparison.OrdinalIgnoreCase));
        if (vandalPath is null) { Console.WriteLine("AGENTS missing Standard Vandal"); return 2; }
        var vandalClass = provider.LoadPackageObject<UBlueprintGeneratedClass>(vandalPath + "_C");
        var vandal = vandalClass?.ClassDefaultObject.Load();
        var chromas = vandal?.GetOrDefault("Chromas", Array.Empty<UObject>()) ?? Array.Empty<UObject>();
        var standardChroma = chromas.FirstOrDefault(c => c is UBlueprintGeneratedClass &&
                                                          c.Name.Contains("Standard", StringComparison.OrdinalIgnoreCase))
                             ?? chromas.FirstOrDefault(c => c is UBlueprintGeneratedClass);
        if (vandal is null) { Console.WriteLine("AGENTS missing Standard Vandal CDO"); return 2; }
        var gunData = await ExportData.Create(vandal, EAssetType.Weapon, standardChroma,
            new ExportChoices(null, ECharacterModels.All), vandal);
        gunData.Name = "Standard Vandal";
        var fpIdle = await ExportIdle(provider, "FP_Core_AK_S0_IdlePose") ?? FpPsa;
        var tpUpperIdle = await ExportIdle(provider, "TP_Core_AK_S0_IdlePose_UB") ?? TpUpperPsa;
        var tpLowerIdle = await ExportIdle(provider, "TP_Core_Idle_LB") ?? TpPsa;
        // These clips are agent-independent and already exported by the pair matrix; reuse the PSAs instead of
        // exporting the same AK reload for all 30 agents.
        var fpReload = Path.Combine(Path.GetDirectoryName(FpPsa)!, "FP_Core_AK_S0_Reload.psa");
        var gnReload = Path.Combine(Path.GetDirectoryName(FpPsa)!, "GN_Core_AK_S0_Reload.psa");
        var tpReloadUpper = Path.Combine(Path.GetDirectoryName(TpUpperPsa)!, "TP_Core_AK_S0_Reload_UB.psa");
        var tpReloadLower = Path.Combine(Path.GetDirectoryName(TpUpperPsa)!, "TP_Core_AK_S0_Reload_LB.psa");
        var gntpReload = Path.Combine(Path.GetDirectoryName(TpUpperPsa)!, "GNTP_Core_AK_S0_Reload.psa");
        foreach (var path in new[] { fpReload, gnReload, tpReloadUpper, tpReloadLower, gntpReload })
            if (!File.Exists(path)) Console.WriteLine("AGENTS missing reload PSA " + path);
        var made = 0;
        foreach (var agentPath in agentPaths)
        {
            var codename = agentPath[(agentPath.IndexOf("/Characters/", StringComparison.OrdinalIgnoreCase) + "/Characters/".Length)..]
                .Split('/')[0];
            var cls = provider.LoadPackageObject<UBlueprintGeneratedClass>(agentPath + "_C");
            var agentAsset = cls?.ClassDefaultObject.Load();
            var characterObject = agentAsset?.GetOrDefault<UObject>("Character");
            var character = characterObject is UBlueprintGeneratedClass characterClass
                ? characterClass.ClassDefaultObject.Load() : characterObject;
            if (agentAsset is null || character is null) { Console.WriteLine("AGENTS_SKIP " + codename + " no-character"); continue; }
            var agentData = await ExportData.Create(character, EAssetType.Character, agentAsset,
                new ExportChoices(null, ECharacterModels.FirstPerson | ECharacterModels.ThirdPerson), agentAsset);
            agentData.Name = codename + " Matrix Agent";
            Dictionary<string, object> Model(object data, bool reorient, string role, string? target = null,
                bool firstPerson = false) => new()
            {
                ["AssetsRoot"] = Assets,
                ["Data"] = data,
                ["Settings"] = new BlenderExportSettings
                {
                    ReorientBones = reorient, FirstPersonCamera = firstPerson, SceneRole = role, SceneTarget = target,
                },
            };
            void Write(string suffix, string display, List<object> steps)
            {
                var scene = new Dictionary<string, object>
                {
                    ["AssetsRoot"] = Assets,
                    ["Data"] = new Dictionary<string, object> { ["Name"] = "Agent30 " + codename + " " + display, ["Type"] = "Scene", ["Steps"] = steps },
                };
                var path = Path.Combine(OutDir, "Agent30_" + codename + "_" + suffix + ".json");
                File.WriteAllText(path, JsonConvert.SerializeObject(scene, Formatting.Indented));
                Console.WriteLine("WROTE " + path);
                made++;
            }
            foreach (var (suffix, target, idle, upper) in new[]
                     {
                         ("fp", "agent:FP", fpIdle, (string?) null),
                         ("tp", "agent:TP", tpLowerIdle, tpUpperIdle),
                     })
            {
                var steps = new List<object> { Model(agentData, true, "agent", firstPerson: suffix == "fp"),
                    Model(gunData, false, "gun", target) };
                var data = new Dictionary<string, object> { ["Name"] = codename + " Idle", ["Type"] = "Animation",
                    ["AnimationPath"] = idle, ["Repeat"] = 1, ["Mode"] = "Replace" };
                if (upper is not null) data["UpperAnimationPath"] = upper;
                steps.Add(new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["SceneTarget"] = target, ["Data"] = data });
                Write(suffix, suffix.ToUpperInvariant() + " Idle", steps);
            }
            if (fpReload is not null && gnReload is not null)
            {
                var steps = new List<object> { Model(agentData, true, "agent", firstPerson: true),
                    Model(gunData, false, "gun", "agent:FP"),
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["SceneTarget"] = "agent:FP", ["Data"] =
                        new Dictionary<string, object> { ["Name"] = codename + " FP Reload", ["Type"] = "Animation",
                            ["AnimationPath"] = fpReload, ["GunAnimationPath"] = gnReload, ["Repeat"] = 1, ["Mode"] = "Replace" } } };
                Write("anim_fp", "FP Reload", steps);
            }
            if (tpReloadUpper is not null && tpReloadLower is not null)
            {
                var animation = new Dictionary<string, object> { ["Name"] = codename + " TP Reload", ["Type"] = "Animation",
                    ["AnimationPath"] = tpReloadLower, ["UpperAnimationPath"] = tpReloadUpper, ["Repeat"] = 1, ["Mode"] = "Replace" };
                if (gntpReload is not null) animation["GunAnimationPath"] = gntpReload;
                var steps = new List<object> { Model(agentData, true, "agent"), Model(gunData, false, "gun", "agent:TP"),
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["SceneTarget"] = "agent:TP", ["Data"] = animation } };
                Write("anim_tp", "TP Reload", steps);
            }
        }
        Console.WriteLine("AGENTS_TOTAL agents=" + agentPaths.Count + " scenes=" + made);
        return 0;
    }

    // One representative skin per base weapon family, on one agent, so every Equippables/Guns/<category>/<gun>
    // folder is exercised (the hand-picked pairs above only cover eight families).
    public static async Task<int> RunFamilies(CUE4ParseViewModel vm)
    {
        Directory.CreateDirectory(OutDir);
        var provider = vm.Provider;
        var families = AssetCatalog.WeaponFamilies(vm.AssetDataBuffers);

        var tejo = LoadPrimary(provider, "ShooterGame/Content/Characters/Cashew/Cashew_PrimaryAsset", "Cashew_PrimaryAsset_C");
        var characterObject = tejo.GetOrDefault<UObject>("Character");
        var characterAsset = characterObject is UBlueprintGeneratedClass characterClass
            ? characterClass.ClassDefaultObject.Load() : characterObject;
        var agentData = await ExportData.Create(characterAsset, EAssetType.Character, tejo,
            new ExportChoices(null, ECharacterModels.FirstPerson | ECharacterModels.ThirdPerson), tejo);
        agentData.Name = "Family Matrix Agent";

        var made = 0;
        var skipped = new List<string>();
        foreach (var family in families)
        {
            var (category, gun) = (family.Category, family.Gun);
            Console.WriteLine("FAMILY " + family.Key + " skins=" + family.Skins.Count);
            UObject? gunCdo = null;
            UObject? chromaClass = null;
            var skinPath = "";
            foreach (var candidate in family.Skins.Take(12))
            {
                var cls = provider.LoadPackageObject<UBlueprintGeneratedClass>(candidate + "_C");
                var cdo = cls?.ClassDefaultObject.Load();
                if (cdo is null) continue;
                var levels = cdo.GetOrDefault("Levels", Array.Empty<UBlueprintGeneratedClass>());
                var chromas = cdo.GetOrDefault("Chromas", Array.Empty<UObject>());
                if (levels.Length == 0) continue;
                gunCdo = cdo;
                chromaClass = chromas.FirstOrDefault(c => c?.Name.Contains("Standard", StringComparison.OrdinalIgnoreCase) == true)
                              ?? chromas.FirstOrDefault();
                skinPath = candidate;
                break;
            }
            if (gunCdo is null)
            {
                Console.WriteLine("FAMILY_SKIP " + category + "/" + gun + " no resolvable skin");
                skipped.Add(category + "/" + gun);
                continue;
            }
            var gunData = await ExportData.Create(gunCdo, EAssetType.Weapon, chromaClass,
                new ExportChoices(null, ECharacterModels.All), gunCdo);
            gunData.Name = gun + " " + category + " Family Gun";
            var fpIdle = await ExportIdle(provider, $"FP_Core_{gun}_S0_IdlePose");
            // Compact ships no 3P idle pose; the pistol families share the BasePistol idle pose.
            var tpUpperIdle = await ExportIdle(provider, $"TP_Core_{gun}_S0_IdlePose_UB")
                              ?? (category == "Sidearms" ? await ExportIdle(provider, "TP_Core_BasePistol_S0_IdlePose_UB") : null);
            var tpLowerIdle = await ExportIdle(provider, "TP_Core_Idle_LB") ?? TpPsa;
            var fpArm = await ExportIdle(provider, $"FP_Core_{gun}_S0_Reload");
            var gnReload = await ExportIdle(provider, $"GN_Core_{gun}_S0_Reload");
            var tpUpper = await ExportIdle(provider, $"TP_Core_{gun}_S0_Reload_UB");
            var tpLower = await ExportIdle(provider, $"TP_Core_{gun}_S0_Reload_LB");
            var gntpReload = await ExportIdle(provider, $"GNTP_Core_{gun}_S0_Reload");
            var prefix = "Family_" + category + "_" + gun;
            Dictionary<string, object> Model(object data, bool reorient, string role, string? target = null,
                bool firstPerson = false) => new()
            {
                ["AssetsRoot"] = Assets,
                ["Data"] = data,
                ["Settings"] = new BlenderExportSettings
                {
                    ReorientBones = reorient, FirstPersonCamera = firstPerson, SceneRole = role, SceneTarget = target,
                },
            };
            foreach (var (suffix, target, fp, idle, upper) in new[]
                     {
                         ("fp", "agent:FP", true, fpIdle, (string?) null),
                         ("tp", "agent:TP", false, tpLowerIdle, tpUpperIdle),
                     })
            {
                if (idle is null || (target == "agent:TP" && upper is null)) { skipped.Add(prefix + "_" + suffix); continue; }
                var steps = new List<object> { Model(agentData, true, "agent", firstPerson: suffix == "fp"),
                    Model(gunData, false, "gun", target) };
                var data = new Dictionary<string, object> { ["Name"] = prefix + " Idle", ["Type"] = "Animation",
                    ["AnimationPath"] = idle, ["Repeat"] = 1, ["Mode"] = "Replace" };
                if (upper is not null) data["UpperAnimationPath"] = upper;
                steps.Add(new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["SceneTarget"] = target, ["Data"] = data });
                var scene = new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["Data"] = new Dictionary<string, object>
                    { ["Name"] = prefix + " " + suffix.ToUpperInvariant(), ["Type"] = "Scene", ["Steps"] = steps } };
                var path = Path.Combine(OutDir, prefix + "_" + suffix + ".json");
                File.WriteAllText(path, JsonConvert.SerializeObject(scene, Formatting.Indented));
                Console.WriteLine("WROTE " + path);
                made++;
            }
            if (fpArm is not null && gnReload is not null)
            {
                var steps = new List<object> { Model(agentData, true, "agent", firstPerson: true),
                    Model(gunData, false, "gun", "agent:FP"),
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["SceneTarget"] = "agent:FP", ["Data"] =
                        new Dictionary<string, object> { ["Name"] = prefix + " FP Reload", ["Type"] = "Animation",
                            ["AnimationPath"] = fpArm, ["GunAnimationPath"] = gnReload, ["Repeat"] = 1, ["Mode"] = "Replace" } } };
                var scene = new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["Data"] = new Dictionary<string, object>
                    { ["Name"] = prefix + " FP Reload", ["Type"] = "Scene", ["Steps"] = steps } };
                var path = Path.Combine(OutDir, prefix + "_anim_fp.json");
                File.WriteAllText(path, JsonConvert.SerializeObject(scene, Formatting.Indented));
                Console.WriteLine("WROTE " + path);
                made++;
            }
            if (tpUpper is not null && tpLower is not null)
            {
                var animation = new Dictionary<string, object> { ["Name"] = prefix + " TP Reload", ["Type"] = "Animation",
                    ["AnimationPath"] = tpLower, ["UpperAnimationPath"] = tpUpper, ["Repeat"] = 1, ["Mode"] = "Replace" };
                if (gntpReload is not null) animation["GunAnimationPath"] = gntpReload;
                var steps = new List<object> { Model(agentData, true, "agent"), Model(gunData, false, "gun", "agent:TP"),
                    new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["SceneTarget"] = "agent:TP", ["Data"] = animation } };
                var scene = new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["Data"] = new Dictionary<string, object>
                    { ["Name"] = prefix + " TP Reload", ["Type"] = "Scene", ["Steps"] = steps } };
                var path = Path.Combine(OutDir, prefix + "_anim_tp.json");
                File.WriteAllText(path, JsonConvert.SerializeObject(scene, Formatting.Indented));
                Console.WriteLine("WROTE " + path + " gunPair=" + (gntpReload is not null));
                made++;
            }
        }
        Console.WriteLine("FAMILIES_TOTAL groups=" + families.Count + " scenes=" + made + " skipped=" + string.Join(",", skipped));
        return 0;
    }

    // Every weapon family has its own 1P idle/pose and 3P upper-body idle; using the AK clips for all of them is
    // what made the old matrix measure a hand that was authored for another gun. Find and export the family's own
    // clips by name, falling back to the shared AK idle only if the package is absent.
    private static AnimationItem? FindAnimation(CUE4Parse.FileProvider.AbstractFileProvider provider, string name)
    {
        var file = provider.Files.Keys.FirstOrDefault(k =>
            k.EndsWith("/" + name + ".uasset", StringComparison.OrdinalIgnoreCase));
        if (file is null) return null;
        return new AnimationItem(file[..^".uasset".Length], name);
    }

    private static async Task<string?> ExportIdle(CUE4Parse.FileProvider.AbstractFileProvider provider, string name)
    {
        if (FindAnimation(provider, name) is not { } item) return null;
        return await Task.Run(() => AnimationExport.ExportPsa(item));
    }

    public static async Task<int> Run(CUE4ParseViewModel vm)
    {
        Directory.CreateDirectory(OutDir);
        var provider = vm.Provider;
        // Locomotion clips are shared by every skin of a weapon family: export each once.
        var locomotion = new Dictionary<string, (string? Path, AnimationExport.AdditiveInfo? Additive)>();
        async Task<(string? Path, AnimationExport.AdditiveInfo? Additive)> Loco(string weapon, string clip, string? fallback = null)
        {
            var key = weapon + "|" + clip;
            if (locomotion.TryGetValue(key, out var cached)) return cached;
            var actual = clip;
            var item = FindAnimation(provider, actual);
            if (item is null && fallback is not null) { actual = fallback; item = FindAnimation(provider, actual); }
            if (item is null) { locomotion[key] = (null, null); return (null, null); }
            var path = await Task.Run(() => AnimationExport.ExportPsa(item));
            var additive = path is null ? null : await AnimationExport.AdditiveBase(item);
            var result = (path, additive);
            locomotion[key] = result;
            Console.WriteLine("LOCO " + clip + (actual == clip ? "" : " (fallback " + actual + ")") + " -> " + (path ?? "null") +
                              " additive=" + (additive?.Type ?? "none"));
            return result;
        }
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

            // Locomotion: walking/running/jumping are additive on the 1P idle (the game layers them), crouch in/out
            // are full clips; the 3P crouch walk/idle/jump are UB+LB pairs. The gun follows R_WeaponPoint.
            Dictionary<string, object> AgentStep(bool firstPerson) => new()
            {
                ["AssetsRoot"] = Assets,
                ["Data"] = agentData,
                ["Settings"] = new BlenderExportSettings { ReorientBones = true, FirstPersonCamera = firstPerson, SceneRole = "agent" },
            };
            Dictionary<string, object> GunStep(string target) => new()
            {
                ["AssetsRoot"] = Assets,
                ["Data"] = gunData,
                ["Settings"] = new BlenderExportSettings { ReorientBones = false, SceneRole = "gun", SceneTarget = target },
            };
            Dictionary<string, object> AnimationStep(string name, string path, string target, string mode = "Replace",
                string? upper = null, object? additive = null, string? gun = null)
            {
                var data = new Dictionary<string, object>
                {
                    ["Name"] = name, ["Type"] = "Animation", ["AnimationPath"] = path, ["Repeat"] = 1, ["Mode"] = mode,
                };
                if (upper is not null) data["UpperAnimationPath"] = upper;
                if (additive is not null) data["Additive"] = additive;
                if (gun is not null) data["GunAnimationPath"] = gun;
                return new Dictionary<string, object> { ["AssetsRoot"] = Assets, ["SceneTarget"] = target, ["Data"] = data };
            }
            void WriteLoco(string suffix, string display, List<object> steps)
            {
                var scene = new Dictionary<string, object>
                {
                    ["AssetsRoot"] = Assets,
                    ["Data"] = new Dictionary<string, object> { ["Name"] = pair.Name + " " + display, ["Type"] = "Scene", ["Steps"] = steps },
                };
                var path = Path.Combine(OutDir, pair.Name + "_loco_" + suffix + ".json");
                File.WriteAllText(path, JsonConvert.SerializeObject(scene, Formatting.Indented));
                Console.WriteLine("WROTE " + path);
            }
            object? AdditiveOf(AnimationExport.AdditiveInfo? info) => info is null ? null : new Dictionary<string, object?>
            {
                ["Type"] = info.Type, ["BasePath"] = info.BasePath, ["BaseFraction"] = info.BaseFraction, ["BaseScaled"] = info.BaseScaled,
            };

            var fpSteps = new Func<List<object>>(() => new List<object> { AgentStep(true), GunStep("agent:FP") });
            if (fpIdle is not null)
            {
                foreach (var (suffix, clip, fallback, display) in new[]
                         {
                             ("walk_fp", "WalkAdd", null, "FP Walk"),
                             ("run_fp", "RunAdd", "FP_Core_Rifle_Run_Additive", "FP Run"),
                             ("jump_fp", "JumpAdd", "FP_Core_Rifle_Jump", "FP Jump"),
                             ("jumpland_fp", "JumpLandAdd", "FP_Core_Rifle_JumpLand", "FP Jump Land"),
                         })
                {
                    if (await Loco(weapon, $"FP_Core_{weapon}_S0_{clip}", fallback) is not ({ } clipPath, { } additive)) continue;
                    var steps = fpSteps();
                    steps.Add(AnimationStep("FP idle", fpIdle, "agent:FP"));
                    steps.Add(AnimationStep(pair.Name + " " + display, clipPath, "agent:FP", "Layer", additive: AdditiveOf(additive)));
                    WriteLoco(suffix, display, steps);
                }
                foreach (var (suffix, clip, display) in new[]
                         {
                             ("crouchin_fp", "CrouchIn", "FP Crouch In"),
                             ("crouchout_fp", "CrouchOut", "FP Crouch Out"),
                         })
                {
                    var path = await ExportIdle(provider, $"FP_Core_{weapon}_S0_{clip}");
                    if (path is null) continue;
                    var steps = fpSteps();
                    steps.Add(AnimationStep(pair.Name + " " + display, path, "agent:FP"));
                    WriteLoco(suffix, display, steps);
                }
            }

            if (tpUpperIdle is not null && tpLowerIdle is not null)
            {
                // The generic TP_Core_CrouchWalk_UB is an unarmed pose. Use the weapon's own crouch hold
                // (Crouch_UB for AK, CrouchPose_UB for the other families) as the static upper body over the
                // generic crouch-walk legs. The weapon-specific CrouchWalk_*_UB clips are a different composition
                // (HMG hands land 1.19 m from the gun target), so they are not used as a full upper here.
                var crouchUpper = await ExportIdle(provider, $"TP_Core_{weapon}_S0_Crouch_UB")
                                  ?? await ExportIdle(provider, $"TP_Core_{weapon}_S0_CrouchPose_UB");
                var crouchWalkLower = await ExportIdle(provider, "TP_Core_CrouchWalkE_LB");
                if (crouchUpper is not null && crouchWalkLower is not null)
                {
                    var steps = new List<object> { AgentStep(false), GunStep("agent:TP") };
                    steps.Add(AnimationStep(pair.Name + " TP Crouch Walk", crouchWalkLower, "agent:TP", upper: crouchUpper));
                    WriteLoco("crouchwalk_tp", "TP Crouch Walk", steps);
                }
                var crouchIdleLower = await ExportIdle(provider, "TP_Core_CrouchIdle_LB");
                if (crouchUpper is not null && crouchIdleLower is not null)
                {
                    var steps = new List<object> { AgentStep(false), GunStep("agent:TP") };
                    steps.Add(AnimationStep(pair.Name + " TP Crouch Idle", crouchIdleLower, "agent:TP", upper: crouchUpper));
                    WriteLoco("crouchidle_tp", "TP Crouch Idle", steps);
                }
                foreach (var (suffix, lowerClip, display) in new[]
                         {
                             ("jump_tp", "TP_Core_JumpE_LB", "TP Jump"),
                             ("jumpland_tp", "TP_Core_JumpLand_LB", "TP Jump Land"),
                         })
                {
                    var lower = await ExportIdle(provider, lowerClip);
                    if (lower is null) continue;
                    var steps = new List<object> { AgentStep(false), GunStep("agent:TP") };
                    steps.Add(AnimationStep(pair.Name + " " + display, lower, "agent:TP", upper: tpUpperIdle));
                    WriteLoco(suffix, display, steps);
                }
            }
        }
        return 0;
    }
}
