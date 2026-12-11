using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CUE4Parse.UE4.Assets.Exports.Animation;
using CUE4Parse.UE4.Objects.UObject;
using ValorantPorting.AppUtils;
using ValorantPorting.Views.Controls;

namespace ValorantPorting.Export;

// Recoverable source properties of an animation, written into the destination-neutral manifest. The cooked sequences
// in VALORANT keep length/rate/additive/root-motion flags and montage notifies/sections/slot segments; compressed
// curves are included when the package still carries them.
public static class AnimationMetadata
{
    public static async Task<List<ExportManifest.ManifestAnimationSource>> FromItemsAsync(IEnumerable<AnimationItem> items)
    {
        var result = new List<ExportManifest.ManifestAnimationSource>();
        foreach (var item in items.Where(i => !string.IsNullOrEmpty(i.ObjectPath)).DistinctBy(i => i.ObjectPath))
        {
            try
            {
                var animation = await AppVM.CUE4ParseVM.Provider.LoadPackageObjectAsync<UAnimationAsset>(item.ObjectPath);
                if (animation is not UAnimSequenceBase sequence) continue;
                result.Add(Build(sequence, item.ObjectPath));
            }
            catch (Exception ex)
            {
                AppLog.Warning($"Animation metadata for {item.Name} couldn't be read ({ex.Message}).");
            }
        }
        return result;
    }

    private static ExportManifest.ManifestAnimationSource Build(UAnimSequenceBase sequence, string objectPath)
    {
        var source = new ExportManifest.ManifestAnimationSource
        {
            Name = sequence.Name,
            ObjectPath = objectPath,
            Type = sequence.ExportType,
            SequenceLength = sequence.SequenceLength,
            RateScale = sequence.RateScale,
            Loop = sequence.bLoop,
            Notifies = sequence.Notifies?.Select(Notify).ToList() ?? new(),
        };

        if (sequence is UAnimSequence anim)
        {
            source.NumFrames = anim.NumFrames;
            source.AdditiveAnimType = anim.AdditiveAnimType.ToString();
            source.RefPoseType = anim.RefPoseType.ToString();
            source.RefPoseSequence = anim.RefPoseSeq?.GetPathName() ?? "";
            source.RefFrameIndex = anim.RefFrameIndex;
            source.RetargetSource = anim.RetargetSource.Text;
            source.RootMotion = anim.bEnableRootMotion;
            source.RootMotionRootLock = anim.RootMotionRootLock.ToString();
            source.ForceRootLock = anim.bForceRootLock;
            if (anim.CompressedCurveNames is { Length: > 0 } names)
                source.CompressedCurveNames.AddRange(names.Select(n => n.DisplayName.Text));
            AddCurves(source, anim.RawCurveData);
            AddCurves(source, anim.CompressedCurveData);
        }
        else if (sequence is UAnimMontage montage)
        {
            source.Sections.AddRange((montage.CompositeSections ?? []).Select(section => new ExportManifest.ManifestSection
            {
                Name = section.SectionName.Text,
                NextSection = section.NextSectionName.Text,
                Time = section.GetTime(),
                LinkMethod = section.LinkMethod.ToString(),
            }));
            source.Slots.AddRange((montage.SlotAnimTracks ?? []).Select(track => Slot(track.SlotName.Text, track.AnimTrack)));
        }
        else if (sequence is UAnimComposite composite)
        {
            source.Slots.Add(Slot("DefaultSlot", composite.AnimationTrack));
        }

        return source;
    }

    private static ExportManifest.ManifestSlot Slot(string name, FAnimTrack? track)
    {
        var slot = new ExportManifest.ManifestSlot { Name = name };
        foreach (var segment in track?.AnimSegments ?? [])
        {
            slot.Segments.Add(new ExportManifest.ManifestSegment
            {
                Animation = segment.AnimReference?.Name ?? "",
                AnimationPath = segment.AnimReference?.ResolvedObject?.GetPathName() ?? "",
                StartPos = segment.StartPos,
                AnimStartTime = segment.AnimStartTime,
                AnimEndTime = segment.AnimEndTime,
                PlayRate = segment.AnimPlayRate,
                LoopingCount = segment.LoopingCount,
            });
        }
        return slot;
    }

    private static ExportManifest.ManifestNotify Notify(FAnimNotifyEvent notify)
    {
        var notifyObject = notify.Notify is { IsNull: false } index ? index.Load() : null;
        var stateObject = notify.NotifyStateClass is { IsNull: false } state ? state.Load() : null;
        var target = notifyObject ?? stateObject;
        return new ExportManifest.ManifestNotify
        {
            Name = notify.NotifyName?.Text ?? "",
            Class = target?.Name ?? "",
            ClassPath = target?.GetPathName() ?? "",
            Time = notify.GetTime(),
            Duration = notify.Duration,
            TrackIndex = notify.TrackIndex,
            TickType = notify.MontageTickType.ToString(),
            TriggerChance = notify.NotifyTriggerChance,
            FilterType = notify.NotifyFilterType.ToString(),
            FilterLOD = notify.NotifyFilterLOD,
            TriggerOnDedicatedServer = notify.bTriggerOnDedicatedServer,
            TriggerOnFollower = notify.bTriggerOnFollower,
            ConvertedFromBranchingPoint = notify.bConvertedFromBranchingPoint,
        };
    }

    private static void AddCurves(ExportManifest.ManifestAnimationSource source, FRawCurveTracks? tracks)
    {
        if (tracks?.FloatCurves is not { Length: > 0 } curves) return;
        foreach (var curve in curves)
        {
            if (source.Curves.Any(c => c.Name == curve.CurveName.Text)) continue;
            source.Curves.Add(new ExportManifest.ManifestCurve
            {
                Name = curve.CurveName.Text,
                Keys = (curve.FloatCurve?.Keys ?? []).Select(key => new ExportManifest.ManifestCurveKey
                {
                    Time = key.Time,
                    Value = key.Value,
                    ArriveTangent = key.ArriveTangent,
                    LeaveTangent = key.LeaveTangent,
                    InterpMode = key.InterpMode.ToString(),
                    TangentMode = key.TangentMode.ToString(),
                }).ToList(),
            });
        }
    }
}
