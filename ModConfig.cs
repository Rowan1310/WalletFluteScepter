using StardewModdingAPI.Utilities;

namespace WalletFluteScepter;

internal sealed class ModConfig
{
    public KeybindList UseReturnScepterKey { get; set; }
        = KeybindList.Parse("R");

    public KeybindList UseHorseFluteKey { get; set; }
        = KeybindList.Parse("H");
}