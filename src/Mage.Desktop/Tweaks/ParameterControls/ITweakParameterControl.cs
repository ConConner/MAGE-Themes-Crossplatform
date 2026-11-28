namespace mage.Tweaks.ParameterControls;

/// <summary>A control that edits the value of a <see cref="TweakParameter"/>.</summary>
public interface ITweakParameterControl
{
    public long? Value { get; set; }
}
