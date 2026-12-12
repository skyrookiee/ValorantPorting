using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.AssetRegistry.Objects;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Objects.Engine;
using ValorantPorting.AppUtils;
using ValorantPorting.Export;
using ValorantPorting.Export.Blender;
using ValorantPorting.Export.Unreal;
using ValorantPorting.Services;
using ValorantPorting.Services.Endpoints;
using ValorantPorting.Views;
using ValorantPorting.Views.Controls;
using StyleSelector = ValorantPorting.Views.Controls.StyleSelector;

namespace ValorantPorting.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StyleImage))]
    [NotifyPropertyChangedFor(nameof(StyleVisibility), nameof(AssetHintVisibility))]
    private IExportableAsset? currentAsset;

    // Explicit source animation slots for the selected agent/weapon (AnimationRelationships), shown under the
    // source path. Empty for buddies/flexes and while the relationship is loading.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RelationshipVisibility))]
    private string relationshipSummary = "";
    [ObservableProperty] private string relationshipDetails = "";
    public Visibility RelationshipVisibility =>
        string.IsNullOrEmpty(RelationshipSummary) ? Visibility.Collapsed : Visibility.Visible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SourceMetadataVisibility))]
    private string sourceMetadata = "";
    public Visibility SourceMetadataVisibility =>
        string.IsNullOrEmpty(SourceMetadata) ? Visibility.Collapsed : Visibility.Visible;

    // Weapon detail: non-null level/chroma overrides for the selected skin. Level changes rebuild it; chroma selection
    // is pushed by StyleSelector.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WeaponOverridesVisibility))]
    private string weaponOverrides = "";
    public Visibility WeaponOverridesVisibility =>
        string.IsNullOrEmpty(WeaponOverrides) ? Visibility.Collapsed : Visibility.Visible;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaterialSummaryVisibility))]
    private string materialSummary = "";
    public Visibility MaterialSummaryVisibility =>
        string.IsNullOrEmpty(MaterialSummary) ? Visibility.Collapsed : Visibility.Visible;
    private WeaponDetailCatalog.SkinDetail? weaponDetail;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AttachmentBrowserVisibility))]
    private ObservableCollection<AttachmentRow> attachmentBrowser = new();
    public Visibility AttachmentBrowserVisibility =>
        AttachmentBrowser.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    private bool attachmentBrowserLoaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CollectibleSummaryVisibility))]
    private string collectibleSummary = "";
    public Visibility CollectibleSummaryVisibility =>
        string.IsNullOrEmpty(CollectibleSummary) ? Visibility.Collapsed : Visibility.Visible;
    private ExportData.CollectibleInfo? collectibleInfo;

    // UI-01 shared inspector: class, UUID, dependency closure and last export result for the selected asset, shown in
    // the common asset panel and updated without blocking selection.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InspectorVisibility))]
    private string inspectorSummary = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InspectorVisibility))]
    private string inspectorDependencies = "";
    public Visibility InspectorVisibility =>
        string.IsNullOrEmpty(InspectorSummary) && string.IsNullOrEmpty(InspectorDependencies)
            ? Visibility.Collapsed
            : Visibility.Visible;
    [ObservableProperty] private string exportStatus = "";
    private string selectedWeaponChroma = "";
    public string SelectedWeaponChroma
    {
        get => selectedWeaponChroma;
        set
        {
            if (!SetProperty(ref selectedWeaponChroma, value)) return;
            RefreshWeaponOverrides();
        }
    }

    // Agents tab: the source UIData.Abilities roster for the selected agent. Model status is joined from the Abilities
    // catalog when it loads, so effect-only slots are labeled instead of missing.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AgentRosterVisibility))]
    private ObservableCollection<AgentAbilityRow> agentRoster = new();
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AgentRosterVisibility))]
    private string agentRosterSummary = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AgentRosterVisibility))]
    private string agentDescription = "";
    public Visibility AgentRosterVisibility => AgentRoster.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    private AgentCatalog.AgentEntry? agentRosterSource;

    partial void OnCurrentAssetChanged(IExportableAsset? value)
    {
        RelationshipSummary = "";
        RelationshipDetails = "";
        SourceMetadata = "";
        agentRosterSource = null;
        AgentRoster = new ObservableCollection<AgentAbilityRow>();
        AgentRosterSummary = "";
        AgentDescription = "";
        weaponDetail = null;
        WeaponOverrides = "";
        MaterialSummary = "";
        selectedWeaponChroma = "";
        collectibleInfo = null;
        CollectibleSummary = "";
        InspectorSummary = "";
        InspectorDependencies = "";
        if (value is not AssetSelectorItem tile) return;

        static string? ShortAssetName(CUE4Parse.UE4.Objects.UObject.FSoftObjectPath path)
        {
            var text = path.AssetPathName.Text;
            if (string.IsNullOrEmpty(text)) return null;
            var name = text[(text.LastIndexOf('.') + 1)..];
            foreach (var suffix in new[] { "_PrimaryDataAsset", "_PrimaryAsset", "_C" })
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) name = name[..^suffix.Length];
            return name.Replace('_', ' ');
        }

        if (CurrentAssetType is not (EAssetType.Character or EAssetType.Weapon))
        {
            try
            {
                var main = tile.MainAsset;
                if (CurrentAssetType == EAssetType.GunBuddy)
                {
                    var levels = main.GetOrDefault<CUE4Parse.UE4.Objects.Engine.UBlueprintGeneratedClass[]>("Levels");
                    if (levels is { Length: > 0 }) SourceMetadata = $"Levels {levels.Length}";
                }
                else if (CurrentAssetType == EAssetType.Flex)
                {
                    var totem = ShortAssetName(main.GetOrDefault<CUE4Parse.UE4.Objects.UObject.FSoftObjectPath>("Totem"));
                    if (!string.IsNullOrEmpty(totem))
                    {
                        totem = totem.Replace("Equippable ", "").Replace(" Totem", "");
                        SourceMetadata = "Totem " + totem;
                    }
                }
            }
            catch (Exception)
            {
                SourceMetadata = "";
            }
            return;
        }

        try
        {
            var main = tile.MainAsset;
            if (CurrentAssetType == EAssetType.Character)
            {
                var role = ShortAssetName(main.GetOrDefault<CUE4Parse.UE4.Objects.UObject.FSoftObjectPath>("Role"));
                var developer = main.GetOrDefault<CUE4Parse.UE4.Objects.UObject.FName>("DeveloperName").Text;
                var shipping = main.GetOrDefault<CUE4Parse.UE4.Objects.UObject.FName>("ShippingName").Text;
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(role)) parts.Add("Role " + role);
                if (!string.IsNullOrEmpty(developer)) parts.Add("Codename " + developer);
                if (!string.IsNullOrEmpty(shipping) && !shipping.Equals(developer, StringComparison.OrdinalIgnoreCase))
                    parts.Add("Shipping " + shipping);
                try
                {
                    var playable = main.GetOrDefault<bool>("bIsPlayableCharacter");
                    parts.Add(playable ? "Playable" : "Not playable");
                    var fxc = ShortAssetName(main.GetOrDefault<CUE4Parse.UE4.Objects.UObject.FSoftObjectPath>("CharacterSelectFXC"));
                    if (!string.IsNullOrEmpty(fxc)) parts.Add("Select FXC " + fxc);
                    var performance = ShortAssetName(main.GetOrDefault<CUE4Parse.UE4.Objects.UObject.FSoftObjectPath>("IntendedCharacterPerformance"));
                    if (!string.IsNullOrEmpty(performance)) parts.Add("Performance " + performance);
                }
                catch (Exception) { }
                SourceMetadata = string.Join("  |  ", parts);
            }
            else
            {
                var theme = ShortAssetName(main.GetOrDefault<CUE4Parse.UE4.Objects.UObject.FSoftObjectPath>("Theme"));
                var tier = ShortAssetName(main.GetOrDefault<CUE4Parse.UE4.Objects.UObject.FSoftObjectPath>("ContentTier"));
                if (theme != null && theme.StartsWith("Theme ", StringComparison.OrdinalIgnoreCase)) theme = theme[6..];
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(theme)) parts.Add("Theme " + theme);
                if (!string.IsNullOrEmpty(tier)) parts.Add("Tier " + tier);
                SourceMetadata = string.Join("  |  ", parts);
            }
        }
        catch (Exception)
        {
            SourceMetadata = "";
        }
        var mainAsset = tile.MainAsset;
        var className = mainAsset?.ExportType ?? tile.Asset?.ExportType ?? "";
        var uuid = UuidOf(mainAsset);
        InspectorSummary = $"{CurrentAssetType}  ·  {(className.Length > 0 ? className : "unknown class")}" +
                           (uuid.Length > 0 ? $"  ·  UUID {uuid}" : "  ·  UUID absent") +
                           "  ·  pak-native source";
        InspectorDependencies = "";
        if (AppVM.CUE4ParseVM?.Provider is { } inspectorProvider && tile.PackagePath.Length > 0)
        {
            var packagePath = tile.PackagePath;
            var assetType = CurrentAssetType;
            _ = Task.Run(() =>
            {
                try
                {
                    var plan = AssetIndex.Plan(inspectorProvider,
                        Path.Combine(App.DataFolder.FullName, "asset-index.json"), packagePath,
                        3, 300, MapExport.LastGameUpdate());
                    var text = plan.RootFound
                        ? $"{plan.Packages.Count} dep packages  ·  {plan.Missing.Count} missing  ·  {plan.Failed} failed"
                        : "dependency root not in asset index";
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        if (ReferenceEquals(currentAsset, tile) && CurrentAssetType == assetType)
                            InspectorDependencies = text;
                    });
                }
                catch (Exception ex)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        if (ReferenceEquals(currentAsset, tile))
                            InspectorDependencies = "dependency scan failed: " + ex.Message;
                    });
                }
            });
        }
        if (CurrentAssetType is not (EAssetType.Character or EAssetType.Weapon)) return;
        var provider = AppVM.CUE4ParseVM?.Provider;
        if (provider == null) return;
        var type = CurrentAssetType;
        var path = tile.PackagePath;
        if (type == EAssetType.Character)
        {
            _ = Task.Run(() =>
            {
                var agent = AgentCatalog.BuildOne(provider, path);
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (!ReferenceEquals(currentAsset, tile)) return;
                    agentRosterSource = agent;
                    RefreshAgentRoster();
                    LoadAbilities(); // model status for the roster; idempotent
                });
            });
        }
        if (type == EAssetType.Weapon)
        {
            LoadAttachmentBrowser(provider);
            _ = Task.Run(() =>
            {
                var detail = WeaponDetailCatalog.Build(provider, path);
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (!ReferenceEquals(currentAsset, tile)) return;
                    weaponDetail = detail;
                    RefreshWeaponOverrides();
                });
            });
        }
        if (type is EAssetType.GunBuddy or EAssetType.Flex)
        {
            _ = Task.Run(() =>
            {
                ExportData.CollectibleInfo? info = null;
                var summary = "";
                if (type == EAssetType.GunBuddy && CollectibleCatalog.BuildBuddy(provider, path) is { } buddy)
                {
                    info = new ExportData.CollectibleInfo
                    {
                        Animation = buddy.Animation,
                        IdleFx = buddy.IdleFx,
                        FireFx = buddy.FireFx,
                    };
                    summary = CollectibleCatalog.Describe(buddy);
                }
                else if (type == EAssetType.Flex && CollectibleCatalog.BuildFlex(provider, path) is { } flex)
                {
                    info = new ExportData.CollectibleInfo
                    {
                        InspectFx = flex.InspectFx,
                        ViewerFx = flex.ViewerFx,
                        Maps = flex.Maps,
                    };
                    summary = CollectibleCatalog.Describe(flex);
                }
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (!ReferenceEquals(currentAsset, tile)) return;
                    collectibleInfo = info;
                    CollectibleSummary = summary;
                });
            });
        }
        _ = Task.Run(() =>
        {
            var result = type == EAssetType.Character
                ? AnimationRelationships.ForAgent(provider, path)
                : AnimationRelationships.ForWeapon(provider, path);
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (!ReferenceEquals(currentAsset, tile)) return;
                RelationshipSummary = result?.Summary ?? "";
                RelationshipDetails = result?.Details ?? "";
            });
        });
    }

    // Rebuilds the agent roster rows from the source UIData entries. Effect-only is known only after the Abilities
    // catalog has loaded; before that the roster is shown without a model-status badge.
    private void RefreshAgentRoster()
    {
        if (agentRosterSource is not { } agent)
        {
            AgentRoster = new ObservableCollection<AgentAbilityRow>();
            AgentRosterSummary = "";
            AgentDescription = "";
            return;
        }
        AgentDescription = agent.Description;
        var abilitiesLoaded = Abilities.Count > 0;
        var rows = agent.Abilities.Select(ability =>
        {
            var model = abilitiesLoaded
                ? Abilities.FirstOrDefault(item =>
                    item.Codename.Equals(agent.Codename, StringComparison.OrdinalIgnoreCase) &&
                    item.Key.Equals(ability.Key, StringComparison.OrdinalIgnoreCase))
                : null;
            return new AgentAbilityRow
            {
                Slot = ability.Slot,
                Key = ability.Key,
                Name = ability.Name,
                Description = ability.Description,
                EffectOnly = abilitiesLoaded && model == null || model is { IsMetadataOnly: true },
            };
        }).ToList();
        AgentRoster = new ObservableCollection<AgentAbilityRow>(rows);
        var effectOnly = rows.Count(row => row.EffectOnly);
        var parts = new List<string> { $"{rows.Count} abilities" };
        if (abilitiesLoaded) parts.Add($"{effectOnly} effects only");
        if (agent.Tags.Count > 0) parts.Add(string.Join(", ", agent.Tags));
        if (!string.IsNullOrEmpty(agent.Uuid)) parts.Add(agent.Uuid);
        AgentRosterSummary = string.Join("  ·  ", parts);
    }

    private void RefreshWeaponOverrides()
    {
        if (weaponDetail is not { } detail)
        {
            WeaponOverrides = "";
            return;
        }
        var index = Math.Clamp(SelectedLevel, 0, Math.Max(0, detail.Levels.Count - 1));
        var level = detail.Levels.ElementAtOrDefault(index);
        var chroma = detail.Chromas.FirstOrDefault(item =>
                         item.Path.Equals(SelectedWeaponChroma, StringComparison.OrdinalIgnoreCase)) ??
                     detail.Chromas.FirstOrDefault();
        WeaponOverrides = WeaponDetailCatalog.Describe(level, chroma, detail);
        RefreshMaterialSummary();
    }

    private int materialGeneration;

    private void RefreshMaterialSummary()
    {
        if (CurrentAssetType != EAssetType.Weapon || currentAsset is not AssetSelectorItem asset ||
            AppVM.CUE4ParseVM?.Provider is not { } provider)
        {
            MaterialSummary = "";
            return;
        }
        var generation = ++materialGeneration;
        var skin = asset.MainAsset;
        var chromaPath = SelectedWeaponChroma;
        var level = SelectedLevel;
        _ = Task.Run(() =>
        {
            try
            {
                UObject? chroma = string.IsNullOrEmpty(chromaPath)
                    ? null
                    : provider.LoadPackageObject<UBlueprintGeneratedClass>(chromaPath);
                var materials = MaterialInspector.Build(skin, chroma, level);
                var text = MaterialInspector.Describe(materials);
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (generation == materialGeneration) MaterialSummary = text;
                });
            }
            catch (Exception ex)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (generation == materialGeneration) MaterialSummary = "material inspect failed: " + ex.Message;
                });
            }
        });
    }

    // One-time attachment browser for the whole family; the 15 registry assets, not 11,929 packages.
    private void LoadAttachmentBrowser(IFileProvider provider)
    {
        if (attachmentBrowserLoaded) return;
        attachmentBrowserLoaded = true;
        var registry = AppVM.CUE4ParseVM?.AssetDataBuffers?.Where(item => item is not null).ToList() ?? new();
        _ = Task.Run(() =>
        {
            var entries = AttachmentCatalog.Build(provider, AssetCatalog.Attachments(registry));
            var rows = entries.Select(entry => new AttachmentRow
            {
                Label = $"{entry.Socket} · {entry.Gun}",
                Details = AttachmentCatalog.Describe(entry) + Environment.NewLine + entry.Base,
            }).ToList();
            Application.Current.Dispatcher.Invoke(() =>
            {
                AttachmentBrowser = new ObservableCollection<AttachmentRow>(rows);
                OnPropertyChanged(nameof(AttachmentBrowserVisibility));
            });
        });
    }

    partial void OnSelectedLevelChanged(int value) => RefreshWeaponOverrides();

    private static string UuidOf(UObject? obj)
    {
        try
        {
            var value = obj?.Properties.FirstOrDefault(prop => prop.Name.Text == "Uuid")?.Tag?.GenericValue;
            return (value?.ToString() ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        }
        catch (Exception) { return ""; }
    }

    private void OnBlenderReceipt(BlenderService.Receipt receipt)
    {
        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            ExportStatus = $"{receipt.Status}  ·  {receipt.Detail}  ·  " +
                           $"imported {BlenderService.ImportedCount} / failed {BlenderService.FailedCount} / " +
                           $"timeout {BlenderService.TimeoutCount}";
        });
    }

    public EAssetType CurrentAssetType;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StyleImage))]
    [NotifyPropertyChangedFor(nameof(StyleVisibility))]
    private List<IExportableAsset> extendedAssets = new();

    
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(LoadingVisibility))]
    private bool isReady;
    
    [ObservableProperty] private ObservableCollection<AssetSelectorItem> outfits = new();
    [ObservableProperty] private ObservableCollection<StyleSelector> styles = new();
    [ObservableProperty] private ObservableCollection<AssetSelectorItem> weapons = new();
    [ObservableProperty] private ObservableCollection<AssetSelectorItem> gunbuddies = new();
    [ObservableProperty] private ObservableCollection<AssetSelectorItem> flexes = new();
    [ObservableProperty] private ObservableCollection<AnimationItem> animations = new();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(SelectedAnimationText), nameof(SelectedAnimationVisibility))]
    private AnimationItem? selectedAnimation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedAnimationRelationshipVisibility))]
    private string selectedAnimationRelationship = "";
    public Visibility SelectedAnimationRelationshipVisibility =>
        string.IsNullOrEmpty(SelectedAnimationRelationship) ? Visibility.Collapsed : Visibility.Visible;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedAnimationSoundsVisibility))]
    private string selectedAnimationSounds = "";
    public Visibility SelectedAnimationSoundsVisibility =>
        string.IsNullOrEmpty(SelectedAnimationSounds) ? Visibility.Collapsed : Visibility.Visible;

    // Riot splits many 3rd person animations into an upper body ("_UB") and a lower body ("_LB") half
    partial void OnSelectedAnimationChanged(AnimationItem? value)
    {
        UpdateRepeatVisibility();
        UpdateSelectedAnimationRelationship();
        UpdateSelectedAnimationSounds(value);
    }

    // UI-07: trace the selected animation to its Wwise events (the AK Hellfire reload has 8 cues).
    private void UpdateSelectedAnimationSounds(AnimationItem? item)
    {
        SelectedAnimationSounds = "";
        if (item == null || AppVM.CUE4ParseVM?.Provider is not { } provider) return;
        _ = Task.Run(() =>
        {
            try
            {
                var sources = AnimationSounds.SourcesOf(item);
                var cues = sources.SelectMany(source => AnimationSounds.Read(provider, source)).ToList();
                var names = cues.Select(cue => cue.EventPath[(cue.EventPath.LastIndexOf('/') + 1)..])
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var text = cues.Count == 0
                    ? ""
                    : $"{cues.Count} sound cue(s) from {sources.Count} source(s)  ·  " +
                      string.Join(", ", names.Take(10)) + (names.Count > 10 ? "…" : "");
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (ReferenceEquals(SelectedAnimation, item)) SelectedAnimationSounds = text;
                });
            }
            catch (Exception)
            {
                // no sound relationship: leave the line hidden
            }
        });
    }

    // Shows which explicit source slots (agent face/lower body, weapon 1P/3P) reference the selected clip. This is
    // source evidence, not a filename guess; the scene agent/gun provide the context.
    private void UpdateSelectedAnimationRelationship()
    {
        SelectedAnimationRelationship = "";
        var item = SelectedAnimation;
        if (item == null) return;
        var provider = AppVM.CUE4ParseVM?.Provider;
        if (provider == null) return;
        var agent = SceneAgent?.Item as AssetSelectorItem;
        var gun = SceneGun?.Item as AssetSelectorItem;
        var ability = SceneAbility;
        if (agent == null && gun == null && ability == null) return;

        _ = Task.Run(() =>
        {
            var found = new List<string>();
            var itemKey = AnimationKey(item);
            void Add(string owner, AnimationRelationships.Result? result)
            {
                if (result == null) return;
                foreach (var entry in result.Entries)
                    if (AnimationKey(entry.ObjectPath) == itemKey)
                        found.Add(owner + " " + entry.Map + "/" + entry.Slot);
            }
            if (agent != null) Add("agent", AnimationRelationships.ForAgent(provider, agent.PackagePath));
            if (gun != null) Add("gun", AnimationRelationships.ForWeapon(provider, gun.PackagePath));
            if (ability != null && !string.IsNullOrEmpty(ability.AbilitySourcePath))
                Add("ability", AnimationRelationships.ForAbility(provider, ability.AbilitySourcePath));
            var text = found.Count == 0
                ? "Not referenced by the scene agent/gun/ability explicit slot maps."
                : "Explicit slot: " + string.Join("  |  ", found.Distinct(StringComparer.OrdinalIgnoreCase).Take(6));
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (ReferenceEquals(SelectedAnimation, item)) SelectedAnimationRelationship = text;
            });
        });
    }

    // Combining any two animations: the legs of one ("lower body") with everything else of another ("upper body"),
    // e.g. an equip while running. Picked with a right-click in the Animations tab.
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CombineVisibility), nameof(CombineHintVisibility), nameof(CombineUpperText))]
    private AnimationItem? upperBodyPick;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CombineVisibility), nameof(CombineHintVisibility), nameof(CombineLowerText))]
    private AnimationItem? lowerBodyPick;
    public Visibility CombineVisibility => UpperBodyPick != null || LowerBodyPick != null ? Visibility.Visible : Visibility.Collapsed;
    public Visibility CombineHintVisibility => CombineVisibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    public string CombineUpperText => UpperBodyPick?.Title ?? "Empty";
    public string CombineLowerText => LowerBodyPick?.Title ?? "Empty";

    [RelayCommand]
    public void UseSelectedAsUpper()
    {
        if (SelectedAnimation is { } item) UpperBodyPick = item;
        else AppLog.Warning("Click an animation in the list first.");
    }

    [RelayCommand]
    public void UseSelectedAsLower()
    {
        if (SelectedAnimation is { } item) LowerBodyPick = item;
        else AppLog.Warning("Click an animation in the list first.");
    }
    public string SelectedAnimationText => SelectedAnimation?.Title ?? "Pick an animation on the left.";
    partial void OnUpperBodyPickChanged(AnimationItem? value) => UpdateRepeatVisibility();
    partial void OnLowerBodyPickChanged(AnimationItem? value) => UpdateRepeatVisibility();

    [RelayCommand]
    public void ClearUpper() => UpperBodyPick = null;

    [RelayCommand]
    public void ClearLower() => LowerBodyPick = null;

    // How many times looping animations (runs, walks, idles) play in a row
    public List<int> RepeatOptions { get; } = [1, 2, 3, 4, 5, 6, 8, 10];
    [ObservableProperty] private int repeatCount = 1;
    // "Play ×N" next to the selected animation when it loops, and next to the combination when either half loops
    [ObservableProperty] private Visibility repeatSingleVisibility = Visibility.Collapsed;
    [ObservableProperty] private Visibility repeatCombinedVisibility = Visibility.Collapsed;

    private void UpdateRepeatVisibility()
    {
        RepeatSingleVisibility = SelectedAnimation?.IsLoop == true ? Visibility.Visible : Visibility.Collapsed;
        RepeatCombinedVisibility = UpperBodyPick?.IsLoop == true || LowerBodyPick?.IsLoop == true ? Visibility.Visible : Visibility.Collapsed;
    }

    [RelayCommand]
    public void ClearCombine()
    {
        UpperBodyPick = null;
        LowerBodyPick = null;
    }

    [RelayCommand]
    public async Task ExportCombinedBlender()
    {
        if (UpperBodyPick is not { } upper || LowerBodyPick is not { } lower)
        {
            MessageBox.Show("Pick both halves first: right-click an animation > \"Use as upper body\", and another > \"Use as lower body\".",
                "Combine animations", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (CheckCombine(upper, lower))
            await SendCombined(upper, lower, $"{upper.Name} + {lower.Name}",
                new SavedScenes.Animation($"{upper.Title} + {lower.Title} (legs)", null, upper.LibraryId, lower.LibraryId, RepeatCount));
    }

    // whether two animations can be combined (same model, full-body skeleton); asks about odd picks
    private static bool CheckCombine(AnimationItem upper, AnimationItem lower)
    {
        const string title = "Combine animations";

        // different skeletons can't be combined (3rd person body, 1st person arms, guns, ...): the file name's first part
        // says which model an animation is for ("TP_" 3rd person, "FP_" 1st person, "CS_" character select, "GN_" gun)
        string ModelOf(AnimationItem item) => item.Name.Split('_')[0].ToUpperInvariant();
        if (ModelOf(upper) != ModelOf(lower))
        {
            MessageBox.Show($"These two animations are for different models ({upper.View} and {lower.View}), so they can't be combined.",
                title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (ModelOf(upper) is not ("TP" or "CS"))
        {
            MessageBox.Show($"Upper and lower body can only be combined on full-body (3rd person) animations, not \"{upper.View}\" ones.",
                title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var warnings = new List<string>();
        if (upper == lower) warnings.Add("Both halves are the same animation.");
        if (upper.Name.EndsWith("_LB")) warnings.Add($"\"{upper.Title}\" is a lower-body animation: as the upper body it will barely move.");
        if (lower.Name.EndsWith("_UB")) warnings.Add($"\"{lower.Title}\" is an upper-body animation: as the lower body the legs will barely move.");
        if (!upper.Name.EndsWith("_UB") && !upper.Name.EndsWith("_LB")) warnings.Add($"\"{upper.Title}\" is a full-body animation: only its upper half is used.");
        if (!lower.Name.EndsWith("_LB") && !lower.Name.EndsWith("_UB")) warnings.Add($"\"{lower.Title}\" is a full-body animation: only its legs are used.");
        return warnings.Count == 0 ||
               MessageBox.Show(string.Join("\n\n", warnings) + "\n\nCombine anyway?", title,
                   MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
    }

    // preset: what it is in the list, kept on the armature for "Save as preset" from Blender
    private async Task SendCombined(AnimationItem upper, AnimationItem lower, string name, SavedScenes.Animation preset)
    {
        if (animationExportRunning) return;
        animationExportRunning = true;
        try
        {
            var timer = Stopwatch.StartNew();
            var lowerPath = await Task.Run(() => AnimationExport.ExportPsa(lower));
            var upperPath = await Task.Run(() => AnimationExport.ExportPsa(upper));
            if (lowerPath is null || upperPath is null) return;

            var sounds = await SoundsFor(upper, lower);
            // UB/LB body clips have a separate 3P gun clip (GNTP) when the game has one; no clip means the gun
            // simply follows the authored hands, never a moved 1P-style gun.
            string? gunPath = null;
            if (AppSettings.Current.AnimationMode == "Replace" &&
                AnimationPairs.GunClipFor(upper, Animations) is { } gunClip)
                gunPath = await Task.Run(() => AnimationExport.ExportPsa(gunClip));
            var metadata = await AnimationMetadata.FromItemsAsync(new[] { upper, lower });
            BlenderService.SendAnimation(name, lowerPath, upperPath, RepeatCount, lower.IsLoop, upper.IsLoop, sounds: sounds,
                mode: AppSettings.Current.AnimationMode, preset: preset, gunAnimationPath: gunPath, metadata: metadata);
            UserLibrary.AddRecent(upper.LibraryId);
            UserLibrary.AddRecent(lower.LibraryId);
            AppLog.Information($"Sent {name} (upper + lower body) to BLENDER in {Math.Round(timer.Elapsed.TotalSeconds, 3)}s.");
            _ = Task.Run(() => MemoryHelper.ReleaseAfterLoading($"After sending {name}"));
        }
        finally
        {
            animationExportRunning = false;
        }
    }

    [ObservableProperty] private ObservableCollection<MapItem> maps = new();
    [ObservableProperty] private MapItem? selectedMap;
    private bool mapsLoaded;

    [ObservableProperty] private ObservableCollection<FinisherItem> finishers = new();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(FinisherVersions))] private FinisherItem? selectedFinisher;
    [ObservableProperty] private FinisherItem.Version? selectedFinisherVersion;
    public IReadOnlyList<FinisherItem.Version> FinisherVersions => SelectedFinisher?.Versions ?? [];
    partial void OnSelectedFinisherChanged(FinisherItem? value) => SelectedFinisherVersion = value?.Versions[0];

    [ObservableProperty] private ObservableCollection<VfxItem> vfxItems = new();
    [ObservableProperty] private VfxItem? selectedVfx;
    [ObservableProperty] private string vfxCount = "";
    private bool vfxLoaded;
    private bool finishersLoaded, finisherExportRunning;
    private bool mapExportRunning;
    private bool animationsLoaded;

    // Animations tab filter ("Show animations for" dropdown). "Follow Blender selection" uses whatever Valorant
    // armature is selected in Blender (reported by the add-on); other entries lock the filter to one model.
    public ObservableCollection<AnimationFilterOption> AnimationFilters { get; } = new()
    {
        new AnimationFilterOption("Follow Blender selection", null, isFollow: true),
        new AnimationFilterOption("All animations", null),
        new AnimationFilterOption("Explicit slots for scene agent + gun", "explicit|scene")
    };

    [ObservableProperty] private AnimationFilterOption? selectedAnimationFilter;
    private string? followedFilterKey;
    private (string Folder, string[] Prefixes, bool SharedAgentAnimations)? activeAnimationFilter;
    private HashSet<string>? explicitFilterKeys;
    private int animationListGeneration;

    // Visible index state for the Animations tab: path-only, building progress, or complete with entry count.
    [ObservableProperty] private string animationIndexState = "Index: path scan";
    [ObservableProperty] private string animationCatalogCount = "";
    [ObservableProperty] private string catalogCoverage = "";

    public event Action? AnimationFilterChanged;
    public event Action? AbilitiesLoaded;

    // "Show:" dropdown next to the search box: everything, only favorites, or recently sent items (newest first).
    public KeyValuePair<ELibraryFilter, string>[] LibraryFilters { get; } =
    [
        new(ELibraryFilter.All, "Show: All"),
        new(ELibraryFilter.Favorites, "★ Favorites"),
        new(ELibraryFilter.Recent, "🕘 Recent")
    ];
    [ObservableProperty] private ELibraryFilter libraryFilter = ELibraryFilter.All;
    public event Action? LibraryFilterChanged;
    partial void OnLibraryFilterChanged(ELibraryFilter value) => LibraryFilterChanged?.Invoke();

    // Abilities tab: every model in the agents' ability folders (Skye's dog, Raze's grenade, ...)
    [ObservableProperty] private ObservableCollection<AbilityItem> abilities = new();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(SelectedAbilityVisibility))] private AbilityItem? selectedAbility;
    [ObservableProperty] private string abilitySlotCensusText = "";
    private bool abilitiesLoaded;
    private bool abilityExportRunning;

    private static readonly System.Text.RegularExpressions.Regex AbilityModel = new(
        @"^ShooterGame/Content/Characters/[^_/][^/]*/S0/Ability_[^/]+/.*(Skelmesh|Staticmesh)\.uasset$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public void LoadAbilities()
    {
        if (abilitiesLoaded || AppVM.CUE4ParseVM is null) return;
        abilitiesLoaded = true;
        var provider = AppVM.CUE4ParseVM.Provider;
        // built in the background (about a second: it reads every ability model), so the window doesn't freeze
        Task.Run(() => BuildAbilityList(provider));
    }

    private void BuildAbilityList(CUE4Parse.FileProvider.IFileProvider provider)
    {
        ValorantNames.WaitUntilLoaded(TimeSpan.FromSeconds(10));
        var infos = new Dictionary<string, (string Name, string Key)?>(StringComparer.OrdinalIgnoreCase);
        (string Name, string Key)? InfoOf(string file)
        {
            var parts = file.Split('/'); // ShooterGame, Content, Characters, Guide, S0, Ability_Q, ...
            var folder = string.Join('/', parts.Skip(2).Take(4));
            if (!infos.TryGetValue(folder, out var info)) infos[folder] = info = AbilityItem.ReadAbilityInfo(provider, folder);
            return info;
        }

        var items = AbilityResolver.BuildList(provider, provider.Files.Keys.Where(p => AbilityModel.IsMatch(p)).ToList(), InfoOf);
        var animations = AnimationCatalog.Build(provider, AppVM.CUE4ParseVM.AssetDataBuffers);
        var roots = AbilityCatalog.Build(provider, animations);
        var primaryPaths = provider.Files.Keys
            .Where(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                          key[(key.LastIndexOf('/') + 1)..].StartsWith("AbilityPrimaryAsset_",
                              StringComparison.OrdinalIgnoreCase));
        var slotCensus = AbilitySlotCensus.Build(provider, primaryPaths).Text;
        var byFolder = items.GroupBy(item => item.Folder, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);
        var rows = new List<AbilityItem>();
        var used = new HashSet<AbilityItem>();
        foreach (var root in roots)
        {
            var folder = root.Root.StartsWith("/Game/") ? root.Root["/Game/".Length..] : root.Root;
            var models = byFolder.GetValueOrDefault(folder) ?? new List<AbilityItem>();
            var row = AbilityItem.ForRoot(root, models);
            rows.Add(row);
            foreach (var model in models) used.Add(model);
        }
        // Any model the root pass could not place is still shown; never silently drop a source model.
        rows.AddRange(items.Where(item => !used.Contains(item)));
        rows = rows.OrderBy(item => item.SortKey, StringComparer.OrdinalIgnoreCase).ToList();

        Application.Current.Dispatcher.Invoke(() =>
        {
            AbilitySlotCensusText = slotCensus;
            Abilities = new ObservableCollection<AbilityItem>(rows);
            RefreshAgentRoster();
            AbilitiesLoaded?.Invoke();
            abilitiesReady.TrySetResult();
            AppLog.Information($"Ability list loaded: {rows.Count} roots " +
                               $"({rows.Count(row => row.RootHasModel)} model, {rows.Count(row => !row.RootHasModel)} effect-only) " +
                               $"from {items.Count} models.");
        });
    }

    [RelayCommand]
    public async Task ExportAbilityBlender()
    {
        if (SelectedAbility is not { } item)
        {
            AppLog.Warning("Select an ability model first.");
            return;
        }

        if (abilityExportRunning) return;
        abilityExportRunning = true;
        try
        {
            if (item.IsMetadataOnly)
            {
                AppLog.Warning($"{item.Title} is effects-only in the source; there is no exportable model.");
                return;
            }
            var timer = Stopwatch.StartNew();
            if (await ExportAbilityData(item) is not { } data) return;
            BlenderService.Send(data, await AbilitySettings(item));
            UserLibrary.AddRecent(item.LibraryId);
            AppLog.Information($"Sent {item.Title} to BLENDER in {Math.Round(timer.Elapsed.TotalSeconds, 3)}s.");
            _ = Task.Run(() => MemoryHelper.ReleaseAfterLoading($"After sending {item.Title}"));
        }
        catch (Exception ex)
        {
            AppLog.Error($"Could not send {item.Title}: {ex.Message}");
        }
        finally
        {
            abilityExportRunning = false;
        }
    }

    // an ability model's export (parts of one model together, placed as in game; a rig with the models on its bones);
    // null if it can't be read
    private static async Task<ExportData?> ExportAbilityData(AbilityItem item)
    {
        var data = new ExportData { Name = item.Title, Type = "Ability" };
        await ExportHelpers.ExportLock.WaitAsync(); // one export at a time (they share ExportHelpers.Tasks)
        try
        {
            await Task.Run(() =>
            {
                var models = item.ModelItems.Count > 0 ? item.ModelItems : new List<AbilityItem> { item };
                foreach (var model in models)
                    data.Parts.AddRange(AbilityResolver.ExportParts(AppVM.CUE4ParseVM.Provider, model));
                data.Effects = AgentEffects.ForAbility(data.Parts); // (Jett's Blade Storm: wind around the knives)
            });
            await Task.WhenAll(ExportHelpers.Tasks.ToArray());
            ExportHelpers.Tasks.Clear();
        }
        finally
        {
            ExportHelpers.ExportLock.Release();
        }

        if (data.Parts.Count > 0) return data;
        AppLog.Warning($"{item.Title}: the model could not be read.");
        return null;
    }

    // where the agent holds it, and the key the Animations tab filters its animations by
    private static async Task<BlenderExportSettings> AbilitySettings(AbilityItem item)
    {
        var (hold1P, hold3P) = await Task.Run(() => AbilityResolver.HoldSockets(AppVM.CUE4ParseVM.Provider, item.Folder));
        return new BlenderExportSettings
        {
            ReorientBones = false, // like guns: ability props animate with their own bone orientation
            AnimationFilterKey = $"ability|{item.Folder}/|{item.AgentName} {item.AbilityName}: {item.Part}",
            HoldSocket1P = hold1P,
            HoldSocket3P = hold3P,
            PresetModel = new { Kind = "ability", AbilityId = item.LibraryId, AbilityName = item.Title }
        };
    }

    // the Abilities list, loaded if it wasn't (presets with an ability look it up there)
    private readonly TaskCompletionSource abilitiesReady = new();
    public Task AbilitiesReady()
    {
        LoadAbilities();
        return abilitiesReady.Task;
    }

    // Weapon upgrade level to export ("Level 1" .. fully upgraded, the default) and which agent models
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(LevelVisibility))]
    private List<string> levelOptions = new();
    [ObservableProperty] private int selectedLevel;
    public Visibility LevelVisibility => LevelOptions.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

    // FP is the player's viewmodel (arms only, no body); TP is the world model used for bots/enemies and the
    // character-select model is separate. Keep the three roles distinct instead of merging them.
    public List<KeyValuePair<ECharacterModels, string>> ModelOptions { get; } = new()
    {
        new(ECharacterModels.All, "All models"),
        new(ECharacterModels.ThirdPerson, "3rd person (bots / enemies)"),
        new(ECharacterModels.FirstPerson, "1st person (player viewmodel)"),
        new(ECharacterModels.CharacterSelect, "Character select"),
        new(ECharacterModels.FirstPerson | ECharacterModels.ThirdPerson, "1st (player) + 3rd (bots)")
    };
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(FirstPersonCameraVisibility))]
    private ECharacterModels selectedModels = ECharacterModels.All;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(FirstPersonCameraVisibility))]
    private Visibility modelVisibility = Visibility.Collapsed;

    // 1st person arms can come with a camera on their "Camera" bone: the in-game view, following the animations
    public bool FirstPersonCamera
    {
        get => AppSettings.Current.FirstPersonCamera;
        set
        {
            AppSettings.Current.FirstPersonCamera = value;
            OnPropertyChanged();
        }
    }

    // a scene sent to Blender: reuse an agent/gun already in the file instead of importing another copy
    public bool ReuseSceneModels
    {
        get => AppSettings.Current.ReuseSceneModels ?? true;
        set
        {
            AppSettings.Current.ReuseSceneModels = value;
            OnPropertyChanged();
        }
    }

    // the game's sounds (gun handling, ability casts, ...) and voice lines (an ultimate's call) that come with animations
    public bool IncludeSoundEffects
    {
        get => !AppSettings.Current.SkipAnimationSounds;
        set
        {
            AppSettings.Current.SkipAnimationSounds = !value;
            OnPropertyChanged();
        }
    }

    // what an animation does on a model that's already animated: replace that animation, go on top of it (only the
    // bones it moves change, e.g. a face animation over a body animation) or play after it (an equip, then its fire)
    public List<string> AnimationModeOptions { get; } = ["Replace its animation", "Add on top", "Play after"];
    private static readonly string[] AnimationModes = ["Replace", "Layer", "Chain"];

    public string AnimationMode
    {
        get => AnimationModeOptions[Math.Max(0, Array.IndexOf(AnimationModes, AppSettings.Current.AnimationMode))];
        set
        {
            AppSettings.Current.AnimationMode = AnimationModes[Math.Max(0, AnimationModeOptions.IndexOf(value))];
            OnPropertyChanged();
            OnPropertyChanged(nameof(ChainOptionsVisibility));
        }
    }

    // "Play after": how long the current animation's last pose takes to ease into the next one, and where the next
    // starts: when the current one ends, or at Blender's current frame (cancelling the rest, like a quick follow-up attack)
    public Visibility ChainOptionsVisibility => AppSettings.Current.AnimationMode == "Chain" ? Visibility.Visible : Visibility.Collapsed;

    public List<string> ChainBlendOptions { get; } = ["None", "0.05 s", "0.1 s", "0.2 s", "0.3 s", "0.5 s"];
    private static readonly double[] ChainBlends = [0, 0.05, 0.1, 0.2, 0.3, 0.5];

    public string ChainBlend
    {
        get
        {
            var index = Array.FindIndex(ChainBlends, b => Math.Abs(b - AppSettings.Current.ChainBlendSeconds) < 1e-6);
            return ChainBlendOptions[index < 0 ? 3 : index];
        }
        set
        {
            AppSettings.Current.ChainBlendSeconds = ChainBlends[Math.Max(0, ChainBlendOptions.IndexOf(value))];
            OnPropertyChanged();
        }
    }

    public List<string> ChainStartOptions { get; } = ["When it ends", "At Blender's current frame"];

    public string ChainStart
    {
        get => ChainStartOptions[AppSettings.Current.ChainFromCurrentFrame ? 1 : 0];
        set
        {
            AppSettings.Current.ChainFromCurrentFrame = value == ChainStartOptions[1];
            OnPropertyChanged();
        }
    }

    public bool IncludeVoiceLines
    {
        get => !AppSettings.Current.SkipAnimationVoiceLines;
        set
        {
            AppSettings.Current.SkipAnimationVoiceLines = !value;
            OnPropertyChanged();
        }
    }

    // the .wav files and moments of an animation's sounds (none when switched off, or it has none)
    // (a mix: the upper body's sounds first, else the legs')
    public async Task<List<AnimationSounds.Placed>?> SoundsFor(AnimationItem item, AnimationItem? lower = null)
    {
        var (effects, voiceLines) = (!AppSettings.Current.SkipAnimationSounds, !AppSettings.Current.SkipAnimationVoiceLines);
        if (!effects && !voiceLines) return null;
        var provider = AppVM.CUE4ParseVM.Provider;
        var sources = AnimationSounds.SourcesOf(item);
        if (lower is not null) sources.AddRange(AnimationSounds.SourcesOf(lower));
        var sounds = await Task.Run(() =>
        {
            var index = AbilityResolver.Shared(provider);
            return AnimationSounds.Prepare(provider, sources, AnimationSounds.IsFirstPerson(item),
                new AnimationSounds.Links(index.FilesUsing, index.FilesUsedBy), effects, voiceLines);
        });
        if (sounds.Count > 0) AppLog.Information($"{item.Title}: {sounds.Count} game sound(s) included (Blender: Video Sequencer).");
        return sounds.Count > 0 ? sounds : null;
    }

    public Visibility FirstPersonCameraVisibility =>
        ModelVisibility == Visibility.Visible && SelectedModels.HasFlag(ECharacterModels.FirstPerson) ? Visibility.Visible : Visibility.Collapsed;

    // The current choices; the level is null when the fully upgraded skin is picked
    public ExportChoices GetExportChoices() => new(
        CurrentAssetType == EAssetType.Weapon && LevelOptions.Count > 1 && SelectedLevel < LevelOptions.Count - 1 ? SelectedLevel : null,
        CurrentAssetType == EAssetType.Character ? SelectedModels : ECharacterModels.All);

    // Update banner: shown when GitHub has a newer release (checked at startup and from Help > Check for updates)
    [ObservableProperty] private Visibility updateVisibility = Visibility.Collapsed;
    [ObservableProperty] private string updateText = "";
    [ObservableProperty] private bool updateIdle = true;
    private UpdateService.Release? availableUpdate;

    public async Task CheckForUpdates(bool manual)
    {
        if (!manual && !UpdateService.IsReleaseBuild) return;
        var release = await UpdateService.FindNewerReleaseAsync();
        if (release is null)
        {
            if (manual)
                MessageBox.Show($"You have the latest version ({UpdateService.CurrentVersion.ToString(3)}), or GitHub couldn't be reached.",
                    "Check for updates", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        availableUpdate = release;
        UpdateText = $"Version {release.Version.ToString(3)} is available (you have {UpdateService.CurrentVersion.ToString(3)}).";
        UpdateVisibility = Visibility.Visible;
    }

    [RelayCommand]
    public async Task InstallUpdate()
    {
        if (availableUpdate is not { } release || !UpdateIdle) return;
        UpdateIdle = false;
        var status = new Progress<string>(text => UpdateText = text);
        if (await UpdateService.InstallAsync(release, status))
        {
            Application.Current.Shutdown(); // the new version is running
            return;
        }

        UpdateIdle = true;
        UpdateText = $"Version {release.Version.ToString(3)} is available, but the update failed. Try again, or download it from GitHub.";
    }

    // the new version's notes (its GitHub release text, from CHANGELOG.md); the release page if it has none
    [RelayCommand]
    public void ShowUpdateNotes()
    {
        if (availableUpdate is not { } release || string.IsNullOrWhiteSpace(release.Notes))
        {
            AppHelper.Launch(availableUpdate?.PageUrl ?? UpdateService.ReleasesPage);
            return;
        }

        ReleaseNotes.Show("What's new", $"What's new in version {release.Version.ToString(3)}", release.Notes, release.PageUrl);
    }

    [RelayCommand]
    public void DismissUpdate() => UpdateVisibility = Visibility.Collapsed;

    public ImageSource StyleImage => currentAsset?.FullSource;

    // " (Level 2)" / " (1st person)" so different picks of the same item get their own Blender collection
    private string ExportNameSuffix()
    {
        var choices = GetExportChoices();
        if (choices.WeaponLevel is { } level) return $" ({LevelOptions[level]})";
        if (choices.Models != ECharacterModels.All) return $" ({ModelOptions.First(o => o.Key == choices.Models).Value})";
        return "";
    }
    public Visibility StyleVisibility => currentAsset is null ? Visibility.Collapsed : Visibility.Visible;

    // The right column: the picked agent/skin's options, or the panel of the Animations / Abilities / Maps tab
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AnimationPanelVisibility), nameof(AbilityPanelVisibility), nameof(MapPanelVisibility),
        nameof(ScenePanelVisibility), nameof(SoundPanelVisibility), nameof(AssetHintVisibility), nameof(FinisherPanelVisibility),
        nameof(ActiveTabTitle), nameof(ActiveTabSubtitle), nameof(GunSidebarVisibility), nameof(VfxPanelVisibility))]
    private EAssetType activeTab;
    public Visibility ScenePanelVisibility => ActiveTab == EAssetType.Scene ? Visibility.Visible : Visibility.Collapsed;
    public Visibility VfxPanelVisibility => ActiveTab == EAssetType.VFX ? Visibility.Visible : Visibility.Collapsed;
    public Visibility AnimationPanelVisibility => ActiveTab == EAssetType.Animation ? Visibility.Visible : Visibility.Collapsed;
    public Visibility AbilityPanelVisibility => ActiveTab == EAssetType.Ability ? Visibility.Visible : Visibility.Collapsed;
    public Visibility MapPanelVisibility => ActiveTab == EAssetType.Map ? Visibility.Visible : Visibility.Collapsed;
    public Visibility FinisherPanelVisibility => ActiveTab == EAssetType.Finisher ? Visibility.Visible : Visibility.Collapsed;
    public Visibility AssetHintVisibility =>
        currentAsset is null && ActiveTab is EAssetType.Character or EAssetType.Weapon or EAssetType.GunBuddy or EAssetType.Flex ? Visibility.Visible : Visibility.Collapsed;
    public Visibility SelectedAnimationVisibility => SelectedAnimation is null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility SelectedAbilityVisibility => SelectedAbility is null ? Visibility.Collapsed : Visibility.Visible;

    public Visibility LoadingVisibility => IsReady ? Visibility.Collapsed : Visibility.Visible;

    // Source-side coverage line for the status bar. Counts come from the registry/provider, not from whichever tab is
    // currently loaded, so the user can see that the catalogs exist before opening them.
    private void UpdateCatalogCoverage()
    {
        var vm = AppVM.CUE4ParseVM;
        if (vm?.Provider == null) return;
        var registry = vm.AssetDataBuffers.Where(a => a is not null).ToList();
        var skins = AssetCatalog.WeaponSkins(registry);
        var melee = skins.Count(path => path.Contains("/Equippables/Melee/", StringComparison.OrdinalIgnoreCase));
        var abilities = vm.Provider.Files.Keys.Count(key =>
            key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
            key[(key.LastIndexOf('/') + 1)..].StartsWith("AbilityPrimaryAsset_", StringComparison.OrdinalIgnoreCase));
        CatalogCoverage = $"{AssetCatalog.Characters(registry).Count} agents · {skins.Count:N0} skins ({melee} melee) · " +
                          $"{abilities} ability objects · {AssetCatalog.MapAssets(registry).Count} maps";
    }

    public async Task Initialize()
    {
        await Task.Run(async () =>
        {
            var loadTime = new Stopwatch();
            loadTime.Start();

            ValorantNames.StartLoading();
            AppVM.CUE4ParseVM =
                new CUE4ParseViewModel(AppSettings.Current.ArchivePath, AppSettings.Current.InstallType);
            await AppVM.CUE4ParseVM.Initialize();
            loadTime.Stop();

            AppLog.Information($"Finished loading game files in {Math.Round(loadTime.Elapsed.TotalSeconds, 3)}s");
            MemoryHelper.ReleaseAfterLoading("Game files loaded");
            IsReady = true;

            AppVM.AssetHandlerVM = new AssetHandlerViewModel();
            Application.Current.Dispatcher.Invoke(() =>
            {
                SelectedAnimationFilter = AnimationFilters[0];
                BlenderSelectionListener.AddonVersionSeen += OnAddonVersionSeen;
                BlenderSelectionListener.Start(OnBlenderSelection);
                BlenderService.ReceiptReceived -= OnBlenderReceipt;
                BlenderService.ReceiptReceived += OnBlenderReceipt;
            });

            await AppVM.AssetHandlerVM.Initialize();
            Application.Current.Dispatcher.Invoke(UpdateCatalogCoverage);
        });
        _ = CheckForUpdates(manual: false);
    }

    public UObject GetSelectedStyles()
    {
        var ObjectStyle = Styles.Select(style =>
            ((StyleSelectorItem)style.Options.Items[style.Options.SelectedIndex]).ObjectData).ToList();
        if (ObjectStyle.Count > 0) return ObjectStyle[0];
        return null;
    }

    [RelayCommand]
    public void Menu(string parameter)
    {
        switch (parameter)
        {
            case "Open_Assets":
                AppHelper.Launch(App.AssetsFolder.FullName);
                break;
            case "Open_Data":
                AppHelper.Launch(App.DataFolder.FullName);
                break;
            case "Open_Exports":
                AppHelper.Launch(App.ExportsFolder.FullName);
                break;
            case "File_Restart":
                AppVM.Restart();
                break;
            case "File_Quit":
                AppVM.Quit();
                break;
            case "Settings_Options":
                AppHelper.OpenWindow<SettingsView>();
                break;
            case "Settings_Startup":
                AppHelper.OpenWindow<StartupView>();
                break;
            case "Tools_Update":
                // TODO
                break;
            case "Help_Discord":
                AppHelper.Launch(Globals.DISCORD_URL);
                break;
            case "Help_GitHub":
                AppHelper.Launch(Globals.GITHUB_URL);
                break;
            case "Help_Update":
                _ = CheckForUpdates(manual: true);
                break;
            case "Help_Addon":
                UpdateAddonInBlender();
                break;
            case "Help_About":
                // TODO
                break;
            case "Settings_Blender":
                AppHelper.OpenWindow<BlenderView>();
                break;
        }
    }

    [RelayCommand]
    public async Task ExportBlender()
    {
        var loadTimez = new Stopwatch();
        loadTimez.Start();

        if (CurrentAsset is not { } sending) return;
        var sendingType = CurrentAssetType;
        var sendingStyle = GetSelectedStyles();
        var sendingChoices = GetExportChoices();
        var sendingMain = sending.MainAsset; // captured now: clicking another tile meanwhile must not change the export
        const int maxAttempts = 5;
        Export.ExportData data = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                data = await ExportData.Create(sending.Asset, sendingType, sendingStyle, sendingChoices, sendingMain);
                break;
            }
            catch (Exception ex) when (attempt < maxAttempts && ex.ToString().Contains("being used by another process"))
            {
                AppLog.Warning($"Export attempt {attempt} hit a file-lock race, retrying...");
                await Task.Delay(250);
            }
        }

        if (data is null)
        {
            ExportStatus = "failed (see log)";
            AppLog.Warning("Export failed after multiple retries.");
            return;
        }

        if (CurrentAssetType is EAssetType.GunBuddy or EAssetType.Flex)
            data.Collectible = collectibleInfo;
        data.Name = currentAsset.DisplayName + ExportNameSuffix();
        try
        {
            ExportManifest.From(data, "blender", currentAsset.PackagePath)
                .Write(Path.Combine(App.ExportsFolder.FullName, "Blender", ExportManifest.SafeName(data.Name)));
        }
        catch (AssetLoadException ex)
        {
            // Strict mode: refuse the send before the manifest claims a complete export.
            ExportStatus = "failed (strict asset validation)";
            AppLog.Warning(ex.Message);
            return;
        }
        var filterKey = BuildAnimationFilterKey(CurrentAssetType, currentAsset);
        var reorient = CurrentAssetType != EAssetType.Weapon;
        BlenderService.Send(data, new BlenderExportSettings
        {
            ReorientBones = reorient,
            AnimationFilterKey = filterKey,
            FirstPersonCamera = CurrentAssetType == EAssetType.Character && FirstPersonCamera &&
                                GetExportChoices().Models.HasFlag(ECharacterModels.FirstPerson),
            PresetModel = sendingType is EAssetType.Character or EAssetType.Weapon
                ? PresetModelOf(new SceneAsset(sending, sendingType, sendingStyle, sendingChoices, data.Name))
                : null
        });
        RegisterSentAsset(filterKey);
        if (currentAsset is ILibraryItem sentItem) UserLibrary.AddRecent(sentItem.LibraryId);
        ExportStatus = "queued for Blender  ·  awaiting receipt";
        loadTimez.Stop();
        AppLog.Information(
            $"Finished exporting {data.Name} to BLENDER in {Math.Round(loadTimez.Elapsed.TotalSeconds, 3)}s");
        _ = Task.Run(() => MemoryHelper.ReleaseAfterLoading($"After exporting {data.Name}"));
    }

    partial void OnSelectedAnimationFilterChanged(AnimationFilterOption? value) => RefreshAnimationFilter();

    private void RefreshAnimationFilter()
    {
        var option = SelectedAnimationFilter ?? AnimationFilters[0];
        var key = option.IsFollow ? followedFilterKey : option.Key;
        explicitFilterKeys = null;
        if (key == "explicit|scene")
        {
            activeAnimationFilter = null;
            explicitFilterKeys = BuildExplicitSceneKeys();
        }
        else
        {
            activeAnimationFilter = AnimationFilterOption.Parse(key);
        }
        AnimationFilters[0].Label = followedFilterKey is null
            ? "Follow Blender selection (select a Valorant armature)"
            : $"Follow Blender selection: {AnimationFilterOption.Describe(followedFilterKey)}";
        AnimationFilterChanged?.Invoke();
    }

    // The game's own slot maps for the scene's selected agent and gun. These are explicit source relationships, not
    // filename guesses. The set is used by the "Explicit slots for scene" filter.
    private HashSet<string> BuildExplicitSceneKeys()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var provider = AppVM.CUE4ParseVM?.Provider;
        if (provider == null) return keys;

        void Add(AnimationRelationships.Result? result)
        {
            if (result == null) return;
            foreach (var entry in result.Entries)
                keys.Add(AnimationKey(entry.ObjectPath));
        }

        if (SceneAgent?.Item is AssetSelectorItem agentTile)
            Add(AnimationRelationships.ForAgent(provider, agentTile.PackagePath));
        if (SceneGun?.Item is AssetSelectorItem gunTile)
            Add(AnimationRelationships.ForWeapon(provider, gunTile.PackagePath));
        return keys;
    }

    private static string AnimationKey(AnimationItem item) => AnimationKey(item.ObjectPath);

    private static string AnimationKey(string objectPath)
    {
        var dot = objectPath.LastIndexOf('.');
        var package = dot > 0 ? objectPath[..dot] : objectPath;
        var name = dot > 0 ? objectPath[(dot + 1)..] : "";
        return AssetIndex.NormalizePackagePath(package) + "|" + name;
    }

    private void AddAnimationFilter(string key)
    {
        if (AnimationFilters.Any(o => o.Key == key)) return;
        AnimationFilters.Add(new AnimationFilterOption(AnimationFilterOption.Describe(key), key));
    }

    // Called with the tag of the armature selected in Blender.
    // Blender running an older add-on than this app: new things (scenes, ...) fail there, so say how to update it
    [ObservableProperty] private Visibility addonWarningVisibility = Visibility.Collapsed;
    [ObservableProperty] private Visibility addonUpdateButtonVisibility = Visibility.Collapsed;
    [ObservableProperty] private string addonWarningText = "";

    private void OnAddonVersionSeen(string version)
    {
        var expected = BlenderAddonInstaller.BuiltInVersion ?? UpdateService.CurrentVersion;
        if (System.Version.TryParse(version, out var addon) && addon >= new Version(expected.Major, expected.Minor, Math.Max(0, expected.Build))) return;
        if (BlenderAddonInstaller.InstalledAddonsUpToDate() && BlenderAddonInstaller.FindBlenders().Any(b => b.AddonVersion != null))
        {
            // the new add-on is installed, Blender just hasn't loaded it yet
            AddonWarningText = $"Blender is still running the old Valorant Porting add-on ({version}). The new one ({expected.ToString(3)}) is " +
                               "already installed: close Blender and open it again.";
            AddonUpdateButtonVisibility = Visibility.Collapsed;
        }
        else
        {
            AddonWarningText = $"Blender is running an older Valorant Porting add-on ({version}) than this app ({expected.ToString(3)}). " +
                               "Click \"Update add-on in Blender\", then close Blender and open it again.";
            AddonUpdateButtonVisibility = Visibility.Visible;
        }

        AddonWarningVisibility = Visibility.Visible;
        AppLog.Warning(AddonWarningText);
    }

    // Help menu / banner: puts the built-in add-on into Blender 5+ (updates older copies; a first install goes into
    // the newest Blender and has to be ticked there once)
    [RelayCommand]
    public void UpdateAddonInBlender()
    {
        const string title = "Blender add-on";
        var version = BlenderAddonInstaller.BuiltInVersion?.ToString(3) ?? "?";
        try
        {
            var updated = BlenderAddonInstaller.UpdateInstalledAddons();
            var blenders = BlenderAddonInstaller.FindBlenders();
            if (updated.Count > 0)
            {
                AddonWarningText = $"The add-on was updated to {version} in Blender {string.Join(", ", updated)}: close Blender and open it again.";
                AddonUpdateButtonVisibility = Visibility.Collapsed;
                MessageBox.Show($"The Valorant Porting add-on was updated to {version} in Blender {string.Join(", ", updated)}.\n\n" +
                                "If Blender is open, close it and open it again: Blender only loads add-ons when it starts.",
                    title, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else if (blenders.Any(b => b.AddonVersion != null))
            {
                MessageBox.Show($"The add-on in Blender {string.Join(", ", blenders.Where(b => b.AddonVersion != null).Select(b => b.Blender.ToString(2)))} " +
                                $"is already version {version} or newer.\n\nIf Blender still uses an old one, close Blender and open it again.",
                    title, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else if (BlenderAddonInstaller.InstallIntoNewestBlender() is { } blender)
            {
                MessageBox.Show($"The Valorant Porting add-on {version} was copied into Blender {blender}.\n\nOne last step, in Blender:\n" +
                                "1. If Blender is open, close it and open it again.\n2. Edit > Preferences > Add-ons, search \"Valorant\".\n3. Tick the box next to Valorant Porting.",
                    title, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("No Blender 5 was found for this Windows user. Install the add-on by hand: in Blender, Edit > Preferences > Add-ons > " +
                                "Install from Disk > the zip in the app's \"Blender Add-ons\" folder.",
                    title, MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"The add-on couldn't be put into Blender ({ex.Message}).\n\nInstall it by hand: in Blender, Edit > Preferences > Add-ons > " +
                            "Install from Disk > the zip in the app's \"Blender Add-ons\" folder.", title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    public void DismissAddonWarning() => AddonWarningVisibility = Visibility.Collapsed;

    public void OnBlenderSelection(string key)
    {
        if (AnimationFilterOption.Parse(key) is null) return;
        key = NormalizeFilterKey(key);
        AddAnimationFilter(key);
        if (key == followedFilterKey) return;
        followedFilterKey = key;
        RefreshAnimationFilter();
    }

    // Models imported before tagging are identified by name only (e.g. codename "Wushu"): reuse an existing entry
    // for the same model, or look the agent's display name up in the Agents tab.
    private string NormalizeFilterKey(string key)
    {
        var parts = key.Split('|');
        if (parts.Length < 4 || parts[0] != "agent") return key;

        var existing = AnimationFilters.FirstOrDefault(o => o.Key is { } k &&
            k.Split('|') is { Length: >= 4 } p && p[0] == "agent" &&
            p[1].Equals(parts[1], StringComparison.OrdinalIgnoreCase) && p[3] == parts[3]);
        if (existing?.Key is not null) return existing.Key;

        var agent = Outfits.FirstOrDefault(o => BuildAnimationFilterKey(EAssetType.Character, o) is { } k &&
            k.Split('|')[1].Equals(parts[1], StringComparison.OrdinalIgnoreCase));
        if (agent is not null) return $"agent|{parts[1]}|{agent.DisplayName.Replace('|', '/')}|{parts[3]}";
        return ValorantNames.Agents.TryGetValue(parts[2], out var named) ? $"agent|{parts[1]}|{named.Name}|{parts[3]}" : key;
    }

    // Key describing the agent or gun being sent to Blender; the add-on stores it on the imported armatures.
    // Agents: agent|<folder>|<name> (the add-on appends TP/FP/CS per model). Weapons: weapon|Equippables/Guns/<category>/<gun>/|<name>.
    private static string? BuildAnimationFilterKey(EAssetType type, IExportableAsset asset)
    {
        var package = asset.PackagePath;
        if (package.StartsWith("/Game/")) package = package["/Game/".Length..];
        var folder = package.Contains('/') ? package[..package.LastIndexOf('/')] : package;
        var name = asset.DisplayName.Replace('|', '/');

        switch (type)
        {
            case EAssetType.Character:
                return $"agent|{folder}/|{name}";
            case EAssetType.Weapon:
            {
                // Animations for a gun and all its skins live under Equippables/Guns/<category>/<gun>/
                // (skins are usually in a subfolder of that, but not always, e.g. the standard Bandit).
                var segments = folder.Split('/');
                var isMelee = segments.Length >= 2 && segments[1].Equals("Melee", StringComparison.OrdinalIgnoreCase);
                var gunFolder = isMelee
                    ? string.Join('/', segments.Take(2))
                    : string.Join('/', segments.Take(Math.Min(4, segments.Length)));
                return $"weapon|{gunFolder}/|{name}";
            }
            case EAssetType.Flex: // its own EQ_ animations, in Equippables/Totems/<flex>/
                return $"item|{folder}/|{name}";
            default:
                return null;
        }
    }

    private void RegisterSentAsset(string? baseKey)
    {
        if (baseKey is null) return;
        if (baseKey.StartsWith("agent|"))
        {
            foreach (var variant in new[] { "TP", "FP", "CS" }) AddAnimationFilter($"{baseKey}|{variant}");
            followedFilterKey = $"{baseKey}|TP";
        }
        else
        {
            AddAnimationFilter(baseKey);
            followedFilterKey = baseKey;
        }

        RefreshAnimationFilter();
    }

    public bool MatchesAnimationContext(AnimationItem item) =>
        (explicitFilterKeys == null || explicitFilterKeys.Contains(AnimationKey(item))) &&
        (activeAnimationFilter is not { } filter || AnimationMatchesFilter(item, filter));

    // Shared agent animations (e.g. TP_Core_AK_* in weapon folders) apply to every agent, and everything in
    // Characters/_Core belongs to every agent (including older clips whose names do not contain "_Core_", such as
    // FP_Rifle_Idle). Other agents' own animations stay out of the filter.
    public static bool AnimationMatchesFilter(AnimationItem item, (string Folder, string[] Prefixes, bool SharedAgentAnimations) filter)
    {
        if (!filter.Prefixes.Any(p => item.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase))) return false;

        var folder = item.Folder + "/";
        if (folder.StartsWith(filter.Folder, StringComparison.OrdinalIgnoreCase)) return true;

        return filter.SharedAgentAnimations &&
               (folder.StartsWith("Characters/_", StringComparison.OrdinalIgnoreCase) ||
                (!folder.StartsWith("Characters/", StringComparison.OrdinalIgnoreCase) &&
                 item.Name.Contains("_Core_", StringComparison.OrdinalIgnoreCase)));
    }

    // Lists the source particle/effect assets. They are metadata-only: no Blender/Unreal particle rebuild is claimed.
    public void LoadVfx()
    {
        if (vfxLoaded || AppVM.CUE4ParseVM is null) return;
        vfxLoaded = true;
        var provider = AppVM.CUE4ParseVM.Provider;
        VfxCount = "VFX: indexing…";
        _ = Task.Run(() =>
        {
            try
            {
                var metadata = MetadataIndex.LoadOrBuild(provider,
                    Path.Combine(App.DataFolder.FullName, "metadata-index.json"), MapExport.LastGameUpdate(),
                    mode: AppSettings.Current.StrictAssetValidation ? AssetLoadMode.Strict : AssetLoadMode.BestEffort);
                var items = VfxCatalog.List(metadata.Index.Particles)
                    .Select(item => new VfxItem(item)).ToList();
                Application.Current.Dispatcher.Invoke(() =>
                {
                    VfxItems = new ObservableCollection<VfxItem>(items);
                    VfxCount = $"{items.Count:N0} VFX assets · metadata-only";
                    AppLog.Information($"VFX list loaded: {items.Count:N0} particle assets (" +
                                       $"{items.Count(item => item.Category == "Finisher"):N0} finisher, " +
                                       $"{items.Count(item => item.Category == "Ability"):N0} ability).");
                });
            }
            catch (Exception ex)
            {
                Application.Current.Dispatcher.Invoke(() => VfxCount = "VFX: index failed");
                AppLog.Warning($"VFX list could not be loaded: {ex.Message}");
            }
        });
    }

    // Lists the maps (names from valorant-api.com) that exist in the local game files.
    public void LoadMaps()
    {
        if (mapsLoaded || AppVM.CUE4ParseVM is null) return;
        mapsLoaded = true;
        ValorantNames.WaitUntilLoaded(TimeSpan.FromSeconds(10));

        var provider = AppVM.CUE4ParseVM.Provider;
        var registry = AppVM.CUE4ParseVM.AssetDataBuffers;
        var files = provider.Files;
        var catalog = MapCatalog.Build(provider, AssetCatalog.MapAssets(registry));
        var externalByUrl = ValorantNames.Maps
            .Where(m => files.ContainsKey("ShooterGame/Content/" + m.MapUrl["/Game/".Length..] + ".umap"))
            .GroupBy(m => m.MapUrl, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        var items = new List<MapItem>();
        var catalogUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var map in catalog)
        {
            if (map.MapUrl.Length == 0) continue;
            catalogUrls.Add(map.MapUrl);
            externalByUrl.TryGetValue(map.MapUrl, out var external);
            var name = map.Name.Length > 0 ? map.Name : external?.Name ?? map.MapUrl[(map.MapUrl.LastIndexOf('/') + 1)..];
            var description = map.Description.Length > 0 ? map.Description :
                external?.Description ?? (map.Narrative.Length > 0 ? map.Narrative : "Other mode");
            var extraParts = new List<string>();
            if (map.Coordinates.Length > 0) extraParts.Add(map.Coordinates);
            if (map.ModeTags.Count > 0) extraParts.Add(string.Join(", ", map.ModeTags));
            extraParts.Add($"{map.Sublevels} sublevels");
            if (map.BuiltData > 0) extraParts.Add($"{map.BuiltData} BuiltData");
            extraParts.Add(map.BakedLighting ? "baked lighting: metadata only" : "baked lighting: none");
            if (map.LevelPaths.Count > 0)
                extraParts.Add($"{map.VisualLevels} visual / {map.PersistentLevels} persistent / {map.StreamingLevels} streaming");
            items.Add(new MapItem(name, map.MapUrl, description, string.Join("  ·  ", extraParts)));
        }

        // A map that exists in the external list but not in the pak registry (new patch) is still shown; the pak
        // worlds remain the source of truth, so an item without a .umap is never added.
        foreach (var external in externalByUrl.Values)
        {
            if (catalogUrls.Contains(external.MapUrl)) continue;
            items.Add(new MapItem(external.Name, external.MapUrl, external.Description));
        }

        items = items.OrderBy(m => m.Details.StartsWith("Other") ? 1 : 0)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Maps = new ObservableCollection<MapItem>(items);
        AppLog.Information($"Map list loaded: {items.Count} maps " +
                           $"({catalog.Count} from pak MapDataAsset/{catalog.Sum(map => map.Sublevels)} sublevels).");
    }

    // Lists the finishers that have models (the ones made only of particles, like Ruination's, come with effects later)
    public void LoadFinishers()
    {
        if (finishersLoaded || AppVM.CUE4ParseVM is null) return;
        finishersLoaded = true;
        var provider = AppVM.CUE4ParseVM.Provider;
        Task.Run(() =>
        {
            ValorantNames.WaitUntilLoaded(TimeSpan.FromSeconds(10));
            var items = new List<FinisherItem>();
            var effectOnly = 0;
            foreach (var finisher in FinisherExport.List(provider))
            {
                try
                {
                    var count = FinisherExport.Models(provider, finisher.FxcPath).Count;
                    if (count == 0) effectOnly++;
                    items.Add(new FinisherItem(finisher, count));
                }
                catch (Exception ex)
                {
                    effectOnly++;
                    items.Add(new FinisherItem(finisher, 0));
                    AppLog.Warning($"Finisher {finisher.Name} couldn't be read ({ex.Message}); shown as effects only.");
                }
            }

            Application.Current.Dispatcher.Invoke(() =>
            {
                Finishers = new ObservableCollection<FinisherItem>(items);
                FinishersLoadedChanged?.Invoke();
            });
            AppLog.Information($"Finishers list loaded: {items.Count} ({items.Count - effectOnly} model, {effectOnly} effects only).");
            MemoryHelper.ReleaseAfterLoading("Finishers list loaded");
        });
    }

    public event Action? FinishersLoadedChanged;

    // The finisher's models in Blender, placed like in game around where the victim fell, each playing its animation
    [RelayCommand]
    public async Task ExportFinisherBlender()
    {
        if (SelectedFinisher is not { } finisher || (SelectedFinisherVersion ?? finisher.Versions[0]) is not { } version)
        {
            AppLog.Warning("Select a finisher first.");
            return;
        }

        if (finisher.EffectOnly)
        {
            AppLog.Warning($"{finisher.Name} is effects-only in the source; there is no mesh to send to Blender.");
            return;
        }

        if (finisherExportRunning) return;
        finisherExportRunning = true;
        try
        {
            var timer = Stopwatch.StartNew();
            var name = version == finisher.Versions[0] ? finisher.Name : $"{finisher.Name} ({version.Label})";
            var data = new ExportData { Name = $"{name} finisher", Type = "Finisher" };
            Dictionary<int, string> animations;
            await ExportHelpers.ExportLock.WaitAsync(); // one export at a time (they share ExportHelpers.Tasks)
            try
            {
                animations = await Task.Run(() => FinisherExport.Parts(AppVM.CUE4ParseVM.Provider, version.FxcPath, data.Parts));
                await Task.WhenAll(ExportHelpers.Tasks.ToArray());
                ExportHelpers.Tasks.Clear();
            }
            finally
            {
                ExportHelpers.ExportLock.Release();
            }

            foreach (var (index, objectPath) in animations)
            {
                var package = objectPath[..objectPath.LastIndexOf('.')].Replace("/Game/", "ShooterGame/Content/"); // as the Animations tab names files
                if (await AnimationExport.ExportPsa(new AnimationItem(package, objectPath[(objectPath.LastIndexOf('.') + 1)..])) is { } psa)
                    data.Parts[index].AnimationPath = psa.Replace("\\", "/");
            }

            if (data.Parts.Count == 0)
            {
                AppLog.Warning($"{name}: no models found in the game files for this finisher.");
                return;
            }

            BlenderService.Send(data, new BlenderExportSettings
            {
                ReorientBones = false, // like ability props: finisher models animate with their own bone orientation
                AnimationFilterKey = $"finisher|Equippables/Finishers/{finisher.Folder}/|{finisher.Name} finisher"
            });
            UserLibrary.AddRecent(finisher.LibraryId);
            AppLog.Information($"Sent {data.Name} ({data.Parts.Count} models, {animations.Count} animated) to BLENDER in {Math.Round(timer.Elapsed.TotalSeconds, 3)}s.");
        }
        catch (Exception ex)
        {
            AppLog.Error($"Could not send the {finisher.Name} finisher: {ex.Message}");
        }
        finally
        {
            finisherExportRunning = false;
            _ = Task.Run(() => MemoryHelper.ReleaseAfterLoading("After finisher export"));
        }
    }

    [RelayCommand]
    public async Task ExportMapBlender()
    {
        if (SelectedMap is not { } map)
        {
            AppLog.Warning("Select a map first.");
            return;
        }

        if (mapExportRunning) return;
        mapExportRunning = true;
        try
        {
            var exported = await Task.Run(() => MapExport.ExportUsd(map));
            if (exported is not { } files) return;

            BlenderService.SendMap(map.Name, files.Scene, files.Materials);
            UserLibrary.AddRecent(map.LibraryId);
            AppLog.Information($"Sent map {map.Name} to BLENDER. Blender may freeze for a while during the import.");
        }
        finally
        {
            mapExportRunning = false;
            _ = Task.Run(() => MemoryHelper.ReleaseAfterLoading("After map export"));
        }
    }

    [RelayCommand]
    public async Task ExportMapUnreal()
    {
        if (SelectedMap is not { } map)
        {
            AppLog.Warning("Select a map first.");
            return;
        }

        if (mapExportRunning) return;
        mapExportRunning = true;
        try
        {
            var manifest = await Task.Run(() => MapExport.ExportUnreal(map));
            if (manifest is null) return;

            UserLibrary.AddRecent(map.LibraryId);
            AppLog.Information($"Exported map {map.Name} for UNREAL: {manifest}. " +
                               "Enable the USDImporter plugin, then run unreal/import_map.py -Manifest=<manifest>.");
        }
        finally
        {
            mapExportRunning = false;
            _ = Task.Run(() => MemoryHelper.ReleaseAfterLoading("After Unreal map export"));
        }
    }

    // Native map bake: keeps the USD stage path above as the visual reference, but exports the source actor and
    // component tree plus the mesh assets so import_map_native.py can build a real level of StaticMeshActors.
    [RelayCommand]
    public async Task ExportMapUnrealNative()
    {
        if (SelectedMap is not { } map)
        {
            AppLog.Warning("Select a map first.");
            return;
        }

        if (mapExportRunning) return;
        mapExportRunning = true;
        try
        {
            var manifest = await Task.Run(() => UnrealMapExport.ExportNative(map));
            if (manifest is null) return;

            UserLibrary.AddRecent(map.LibraryId);
            AppLog.Information($"Exported NATIVE map {map.Name} for UNREAL: {manifest}. " +
                               "Run unreal/import_map_native.py -Manifest=<manifest> to build the level " +
                               "(GLTF meshes, native actors, instancing and lights).");
        }
        finally
        {
            mapExportRunning = false;
            _ = Task.Run(() => MemoryHelper.ReleaseAfterLoading("After native Unreal map export"));
        }
    }

    // Lists every animation sequence in the game from the asset registry and the pak file scan (once).
    public void LoadAnimations()
    {
        if (animationsLoaded || AppVM.CUE4ParseVM is null) return;
        animationsLoaded = true;
        ValorantNames.WaitUntilLoaded(TimeSpan.FromSeconds(10));
        // ability names with their current keys (the files use old keybinds for some agents)
        try
        {
            var slots = SoundAbilities.Shared(AppVM.CUE4ParseVM.Provider, ValorantNames.Agents);
            var index = AbilityResolver.Shared(AppVM.CUE4ParseVM.Provider);
            // the ability whose effects play the animation, else the one whose folder it's in
            AnimationNamer.AbilityLookup = (agent, letter, path) =>
                (path is null ? null : index.OwnerAbilityLetter(path, agent) is { } owner ? slots.ForFolder(agent, owner) : null)?.ToString() ??
                slots.ForFolder(agent, letter)?.ToString();
        }
        catch (Exception ex)
        {
            AppLog.Warning($"Ability keys for animation names unavailable ({ex.Message}).");
        }

        // The registry may contain none or only some animations (Valorant 13.11 reports zero AnimSequence entries).
        // AnimationCatalog unions the registry, the /anim path scan and the cached class-based index. The index is
        // what finds animations stored outside /anim (live narrative, finisher VFX, skin-specific montages, buddies).
        var provider = AppVM.CUE4ParseVM.Provider;
        var registry = AppVM.CUE4ParseVM.AssetDataBuffers.Where(a => a is not null).ToList();
        var animationIndexPath = Path.Combine(App.DataFolder.FullName, "animation-index.json");
        var animationIndex = AnimationIndex.TryLoadCurrent(animationIndexPath, provider, MapExport.LastGameUpdate());
        AnimationIndexState = animationIndex == null
            ? "Index: path scan (building in background)"
            : CompleteIndexText(animationIndex);
        if (animationIndex == null)
        {
            _ = Task.Run(() =>
            {
                try
                {
                    var built = AnimationIndex.LoadOrBuild(provider, animationIndexPath, MapExport.LastGameUpdate(),
                        (done, total) =>
                        {
                            if (done % 10000 != 0 && done != total) return;
                            Application.Current.Dispatcher.BeginInvoke(() =>
                                AnimationIndexState = $"Index: building {done:N0}/{total:N0}…");
                        },
                        AppSettings.Current.StrictAssetValidation ? AssetLoadMode.Strict : AssetLoadMode.BestEffort);
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        AnimationIndexState = CompleteIndexText(built.Index);
                        ApplyAnimationCatalog(provider, registry, built.Index.Entries);
                    });
                    AppLog.Information($"Animation index ready: {built.Index.Entries.Count:N0} assets ({built.Failed} failed).");
                }
                catch (Exception ex)
                {
                    Application.Current.Dispatcher.BeginInvoke(() =>
                        AnimationIndexState = "Index: path scan (build failed)");
                    AppLog.Warning($"Animation index could not be built ({ex.Message}); using the path scan only.");
                }
            });
        }

        ApplyAnimationCatalog(provider, registry, animationIndex?.Entries);
    }

    // Cache age is part of the index state so a stale catalog is visible instead of silently presented as current.
    private static string CompleteIndexText(AnimationIndex.Index index)
    {
        var age = MetadataIndex.AgeText(index.BuiltAtUtc);
        return $"Index: complete · {index.Entries.Count:N0}" + (age.Length > 0 ? $" · cache {age}" : "");
    }

    // Rebuilds the Animations list from a path catalog plus optional class-index entries. Used on first load and when
    // the background index finishes, so new entries appear without restarting the app.
    private void ApplyAnimationCatalog(IFileProvider provider, List<FAssetData> registry,
        IReadOnlyList<AnimationIndex.Entry>? indexed)
    {
        var selectedName = SelectedAnimation?.Name;
        var items = AnimationCatalog.WithFullBodyPairs(AnimationCatalog.Build(provider, registry, indexed))
            .OrderBy(a => a.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var generation = ++animationListGeneration;
        Animations = new ObservableCollection<AnimationItem>(items);
        AnimationCatalogCount = $"{items.Count:N0} listed";
        RestoreSelectedAnimation(selectedName);
        AppLog.Information($"Animation list loaded: {items.Count:N0} entries" +
                           (indexed is null ? " (class index not built yet)" : $" (class index: {indexed.Count:N0})") + ".");

        // montages: hide the ones that only repeat animations already listed, mark the ones playing several in a row
        Task.Run(() =>
        {
            var result = AnimationMontages.ClassifyCached(provider, items, MapExport.LastGameUpdate());
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (generation != animationListGeneration) return;
                foreach (var (montage, clips) in result.Sequences) montage.MakeSequence(clips);
                foreach (var (clip, montage) in result.Wrappers)
                {
                    clip.Wrapper = montage;
                    clip.SetPairingEvidence("montage anim track");
                }
                foreach (var additive in result.Additive) additive.IsAdditive = true;
                // (a "full body" pair of two hidden halves, e.g. two blend spaces, goes too)
                var visible = items.Where(i => !result.Hidden.Contains(i) &&
                    !(i.Kind == EAnimationKind.FullBody && (result.Hidden.Contains(i.UpperHalf!) || result.Hidden.Contains(i.LowerHalf!))))
                    .ToList();
                AnimationPairs.LabelPairs(visible);
                Animations = new ObservableCollection<AnimationItem>(visible);
                AnimationCatalogCount = $"{visible.Count:N0} listed";
                RestoreSelectedAnimation(selectedName);
                AnimationFilterChanged?.Invoke();
                AppLog.Information($"Animation list: {result.Hidden.Count} hidden (montages repeating listed animations, blend spaces " +
                                   $"and other non-animations), {result.Sequences.Count} sequences, {result.Additive.Count} additive.");
            });
            MemoryHelper.ReleaseAfterLoading("Animation montages sorted");
        });
    }

    private void RestoreSelectedAnimation(string? name)
    {
        if (string.IsNullOrEmpty(name)) return;
        var match = Animations.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (match != null) SelectedAnimation = match;
    }

    [RelayCommand]
    public async Task ExportAnimationBlender()
    {
        if (SelectedAnimation is not { } item)
        {
            AppLog.Warning("Select an animation first.");
            return;
        }

        if (animationExportRunning) return; // ignore double-click spam while an export is running
        if (!ConfirmAdditive(item)) return;
        animationExportRunning = true;
        try
        {
            if (item.Kind == EAnimationKind.FullBody)
            {
                animationExportRunning = false;
                await SendCombined(item.UpperHalf!, item.LowerHalf!, item.Name,
                    new SavedScenes.Animation(item.Title, item.LibraryId, null, null, RepeatCount));
                UserLibrary.AddRecent(item.LibraryId);
                return;
            }

            var timer = Stopwatch.StartNew();
            var clips = item.Kind == EAnimationKind.Sequence ? item.Clips : [item];
            var paths = new List<string>();
            foreach (var clip in clips)
            {
                var path = await Task.Run(() => AnimationExport.ExportPsa(clip));
                if (path is null) return;
                paths.Add(path);
            }

            var metadata = await AnimationMetadata.FromItemsAsync(clips);
            var sounds = await SoundsFor(item);
            // put on top of an animation, an additive one brings its base pose: only its change from it is added
            var additive = AppSettings.Current.AnimationMode == "Layer" && clips.Count == 1 ? await AnimationExport.AdditiveBase(item) : null;
            // a 1st person arm clip plays with the gun's own GN clip (reload's magazine, equip/fire's charging handle)
            string? gunPath = null;
            if (item.Kind == EAnimationKind.Single && AppSettings.Current.AnimationMode == "Replace" &&
                AnimationPairs.GunClipFor(item, Animations) is { } gunClip)
                gunPath = await Task.Run(() => AnimationExport.ExportPsa(gunClip));
            var effects = await Task.Run(() => AgentEffects.FromAnimation(AnimationSounds.SourcesOf(item).Take(1)));
            if (effects is { Count: > 0 }) AppLog.Information($"{item.Title}: {effects.Count} particle effect(s) included.");
            BlenderService.SendAnimation(item.Name, paths[0], repeat: item.IsLoop ? RepeatCount : 1, lowerLoops: item.IsLoop,
                sequencePaths: paths.Count > 1 ? paths : null, sounds: sounds, mode: AppSettings.Current.AnimationMode, additive: additive,
                preset: new SavedScenes.Animation(item.Title, item.LibraryId, null, null, item.IsLoop ? RepeatCount : 1), effects: effects,
                gunAnimationPath: gunPath, metadata: metadata);
            UserLibrary.AddRecent(item.LibraryId);
            AppLog.Information($"Sent animation {item.Name} to BLENDER in {Math.Round(timer.Elapsed.TotalSeconds, 3)}s (applies to the selected armature).");
            _ = Task.Run(() => MemoryHelper.ReleaseAfterLoading($"After sending {item.Name}"));
        }
        finally
        {
            animationExportRunning = false;
        }
    }

    private bool animationExportRunning;

    // An additive animation sent on its own ("Replace" or "Play after") breaks the model: it only holds a change. Asks to
    // put it on top instead (the mode switches to "Add on top"), send it anyway, or not send it. False: not sent.
    private bool ConfirmAdditive(AnimationItem item)
    {
        if (!item.IsAdditive || AppSettings.Current.AnimationMode == "Layer") return true;
        // Self-base additives (ABPT_AnimFrame with the sequence as its own reference, frame 0) are exported composed,
        // so they are full animations at this point and can be sent with "Replace".
        try
        {
            if (AppVM.CUE4ParseVM.Provider.TryLoadPackageObject(item.ObjectPath, out CUE4Parse.UE4.Assets.Exports.Animation.UAnimSequence sequence) &&
                AnimationExport.IsSelfBaseAdditive(sequence))
            {
                AppLog.Information($"{item.Title} is a self-base additive; exporting it composed against frame 0.");
                return true;
            }
        }
        catch (Exception)
        {
            // fall back to the normal additive warning
        }
        var answer = MessageBox.Show(
            $"\"{item.Title}\" is an additive animation: it only adds movement on top of another animation, so on its own " +
            "the model will look broken.\n\nApply a normal animation to the model first (a run, an idle...), then send this one " +
            "with \"Add on top\".\n\nYes: send it with \"Add on top\" now.\nNo: send it on its own anyway.",
            "Additive animation", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
        if (answer == MessageBoxResult.Cancel) return false;
        if (answer == MessageBoxResult.Yes) AnimationMode = AnimationModeOptions[1];
        return true;
    }

    [RelayCommand]
    public async Task ExportUnreal()
    {
        var loadTimez = new Stopwatch();
        loadTimez.Start();
        var data = await ExportData.Create(CurrentAsset.Asset, CurrentAssetType, GetSelectedStyles(), GetExportChoices());
        data.Name = currentAsset.DisplayName + ExportNameSuffix();
        var unreal = await ValorantPorting.Export.Unreal.UnrealGltfExport.Export(data, currentAsset.PackagePath);
        AppLog.Information($"Unreal files: {unreal.Meshes.Count} glTF, {unreal.Textures.Count} texture(s), " +
                           $"{unreal.Failures.Count} failure(s). Manifest: {unreal.Manifest}");
        UnrealService.Send(data);
        loadTimez.Stop();
        AppLog.Information(
            $"Finished exporting {data.Name} to UNREAL in {Math.Round(loadTimez.Elapsed.TotalSeconds, 3)}s");
    }
}