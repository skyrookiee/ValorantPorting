using CommunityToolkit.Mvvm.ComponentModel;
using ValorantPorting.AppUtils;
using ValorantPorting.Export;

namespace ValorantPorting.Views.Controls;

// One metadata-only particle/effect asset in the VFX tab. No mesh export or fake visual parity.
public partial class VfxItem : ObservableObject, ILibraryItem
{
    public VfxItem(VfxCatalog.Item item)
    {
        Name = item.Name;
        Path = item.Path;
        Category = item.Category;
        Details = item.Details;
        IsFavorite = UserLibrary.IsFavorite(LibraryId);
    }

    [ObservableProperty] private bool isFavorite;
    public string LibraryId => "vfx:" + Path;
    public int RecentRank => UserLibrary.RecentRank(LibraryId);
    public string Name { get; }
    public string Path { get; }
    public string Category { get; }
    public string Details { get; }

    public bool Match(string filter)
    {
        foreach (var word in filter.Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
            if (!Name.Contains(word, System.StringComparison.OrdinalIgnoreCase) &&
                !Category.Contains(word, System.StringComparison.OrdinalIgnoreCase) &&
                !Details.Contains(word, System.StringComparison.OrdinalIgnoreCase))
                return false;
        return true;
    }
}
