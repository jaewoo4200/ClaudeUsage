using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>Everything a drawing depends on. The drawing is reused while this stays equal.</summary>
internal sealed record CompanionArtworkKey(
    CompanionKind Kind,
    PetMood Mood,
    double Pressure,
    double AvatarSize,
    CompanionPalette Palette)
{
    /// <summary>
    /// Leaves out what the character does not show, so a change of it does not start a new drawing.
    /// Only Mimo's chest light and Pico's battery show the exact pressure.
    /// </summary>
    public static CompanionArtworkKey Create(
        CompanionKind kind,
        PetMood mood,
        double pressure,
        double avatarSize,
        CompanionPalette palette) => new(
            kind,
            mood,
            kind is CompanionKind.Mimo or CompanionKind.Pico ? pressure : 0,
            avatarSize,
            kind == CompanionKind.Mimo ? palette : new CompanionPalette { State = palette.State });
}

/// <summary>One property of one part that follows the pose.</summary>
/// <param name="Target">The transform or element that owns the property.</param>
/// <param name="Property">The animated property.</param>
/// <param name="Value">Reads the property's value from a pose.</param>
/// <param name="Loop">The endless loop Mimo uses for this part.</param>
internal sealed record MotionChannel(
    IAnimatable Target,
    DependencyProperty Property,
    Func<CompanionPose, double> Value,
    MimoLoopPart Loop);

/// <summary>A finished drawing on a canvas of 100 by 100 units, with its moving parts.</summary>
internal sealed record CompanionArtwork(
    CompanionArtworkKey Key,
    Canvas Root,
    IReadOnlyList<MotionChannel> Channels)
{
    public static CompanionArtwork Draw(CompanionArtworkKey key)
    {
        var scene = new CompanionScene(key);
        Action<CompanionScene> draw = key.Kind switch
        {
            CompanionKind.Mimo => MimoCharacter.Draw,
            CompanionKind.Lumi => LumiCharacter.Draw,
            CompanionKind.Kumo => KumoCharacter.Draw,
            CompanionKind.Dot => DotCharacter.Draw,
            CompanionKind.Navi => NaviCharacter.Draw,
            CompanionKind.Bori => BoriCharacter.Draw,
            CompanionKind.Muru => MuruCharacter.Draw,
            CompanionKind.Tori => ToriCharacter.Draw,
            CompanionKind.Pico => PicoCharacter.Draw,
            _ => throw new ArgumentOutOfRangeException(nameof(key), key.Kind, null),
        };
        draw(scene);
        return new CompanionArtwork(key, scene.Root, scene.Channels);
    }
}
