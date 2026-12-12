namespace ValorantPorting.Views.Controls;

// One row in the Agents tab roster: the source UIData.Abilities entry, not a model. Model status is joined from the
// Abilities catalog so an effect-only slot is labeled instead of looking like a missing export.
public sealed class AgentAbilityRow
{
    public string Slot { get; init; } = "";
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public bool EffectOnly { get; init; }
    public string Label => $"{Key} · {Name}" + (EffectOnly ? "  ·  effects only" : "");
}
