using System;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using Microsoft.Xna.Framework;

namespace WalletFluteScepter;

internal interface IGenericModConfigMenuApi
{
    void Register(
        IManifest mod,
        Action reset,
        Action save,
        bool titleScreenOnly = false
    );

    void Unregister(IManifest mod);

    void AddKeybindList(
        IManifest mod,
        Func<KeybindList> getValue,
        Action<KeybindList> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        string? fieldId = null
    );
}

internal interface ISpecialPowerApi
{
    bool RegisterPowerCategory(
        string uniqueID,
        Func<string> displayName,
        string iconTexture
    );

    bool RegisterPowerCategory(
        string uniqueID,
        Func<string> displayName,
        string iconTexture,
        Point sourceRectPosition,
        Point sourceRectSize
    );
}