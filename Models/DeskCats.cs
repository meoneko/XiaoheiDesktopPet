using System;

namespace XiaoheiDesktopPet.Models;

public static class DeskCats
{
    public const string Xiaohei = "xiaohei";
    public const string Calico = "calico";

    public static bool IsKnown(string? id) => id is Xiaohei or Calico;

    public static string OtherThan(string skinId)
        => string.Equals(skinId, Xiaohei, StringComparison.OrdinalIgnoreCase) ? Calico : Xiaohei;
}
