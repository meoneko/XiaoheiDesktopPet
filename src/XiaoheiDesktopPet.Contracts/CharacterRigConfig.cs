namespace XiaoheiDesktopPet.Contracts;

/// <summary>
/// Normalized (0..1) pivot, eye-socket, and palette metadata serialized in rig.json.
/// </summary>
public sealed class CharacterRigConfig
{
    public double MainCenterX { get; init; } = 0.5;
    public double NeckPivotX { get; init; } = 0.5;
    public double NeckPivotY { get; init; } = 0.55;
    public double TailPivotX { get; init; } = 0.72;
    public double TailPivotY { get; init; } = 0.84;
    public double EarLeftPivotX { get; init; } = 0.20;
    public double EarLeftPivotY { get; init; } = 0.24;
    public double EarRightPivotX { get; init; } = 0.64;
    public double EarRightPivotY { get; init; } = 0.24;

    public double MainLeftEyeX { get; init; } = 0.24;
    public double MainLeftEyeY { get; init; } = 0.37;
    public double MainRightEyeX { get; init; } = 0.60;
    public double MainRightEyeY { get; init; } = 0.37;
    public double MainEyeRx { get; init; } = 0.078;
    public double MainEyeRy { get; init; } = 0.062;

    public double MiniCenterX { get; init; } = 0.50;
    public double MiniLeftEyeX { get; init; } = 0.36;
    public double MiniLeftEyeY { get; init; } = 0.47;
    public double MiniRightEyeX { get; init; } = 0.72;
    public double MiniRightEyeY { get; init; } = 0.46;
    public double MiniEyeRx { get; init; } = 0.095;
    public double MiniEyeRy { get; init; } = 0.096;

    public string EyelidColorHex { get; init; } = "#2A272D";
    public string IrisColorHex { get; init; } = "#2C292F";
    public string PupilColorHex { get; init; } = "#141218";
    public string BlushColorHex { get; init; } = "#FF8FA3";
}
