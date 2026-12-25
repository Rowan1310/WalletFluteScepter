
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.Xna.Framework;

using StardewModdingAPI;
using StardewModdingAPI.Events;

using StardewValley;
using StardewValley.Characters;
using StardewValley.GameData.Powers;
using StardewValley.Tools;

namespace WalletFluteScepter;

internal sealed class ModEntry : Mod
{
    private const string ScepterItemId =
        "(T)ReturnScepter";

    private const string HorseFluteItemId =
        "(O)911";

    private const string ScepterWalletFlag =
        "Rowan1310.WalletFluteScepter/HasReturnScepter";

    private const string HorseFluteWalletFlag =
        "Rowan1310.WalletFluteScepter/HasHorseFlute";

    private const string ScepterPowerId =
        "Rowan1310.WalletFluteScepter_ReturnScepter";

    private const string HorseFlutePowerId =
        "Rowan1310.WalletFluteScepter_HorseFlute";

    private ModConfig Config = new();

    private bool SuppressInventoryConversion;

    private bool AutoMountPending;

    private int AutoMountTicks;

    private int AutoMountAttemptCooldown;

    public override void Entry(IModHelper helper)
    {
        Config = helper.ReadConfig<ModConfig>();

        helper.Events.Content.AssetRequested += OnAssetRequested;

        helper.Events.GameLoop.GameLaunched += OnGameLaunched;

        helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;

        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;

        helper.Events.Player.InventoryChanged += OnInventoryChanged;

        helper.Events.Input.ButtonPressed += OnButtonPressed;
    }

    // ---------------------------------------------------------
    // GAME LAUNCHED
    // ---------------------------------------------------------

    private void OnGameLaunched(
        object? sender,
        GameLaunchedEventArgs e
    )
    {
        RegisterGenericModConfigMenu();

        RegisterSpecialPowerCategory();
    }

    // ---------------------------------------------------------
    // GMCM
    // ---------------------------------------------------------

    private void RegisterGenericModConfigMenu()
    {
        IGenericModConfigMenuApi? api =
            Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>(
                "spacechase0.GenericModConfigMenu"
            );

        if (api is null)
            return;

        api.Register(
            ModManifest,
            reset: () => Config = new ModConfig(),
            save: () => Helper.WriteConfig(Config)
        );

        api.AddKeybindList(
            ModManifest,
            () => Config.UseReturnScepterKey,
            value => Config.UseReturnScepterKey = value,
            () => "Use Return Scepter",
            () => "Activate the Return Scepter stored in the wallet.",
            nameof(Config.UseReturnScepterKey)
        );

        api.AddKeybindList(
            ModManifest,
            () => Config.UseHorseFluteKey,
            value => Config.UseHorseFluteKey = value,
            () => "Use Horse Flute",
            () => "Summon your horse and automatically mount it.",
            nameof(Config.UseHorseFluteKey)
        );
    }

    // ---------------------------------------------------------
    // SPECIAL POWER UTILITIES
    // ---------------------------------------------------------

    private void RegisterSpecialPowerCategory()
    {
        ISpecialPowerApi? api =
            Helper.ModRegistry.GetApi<ISpecialPowerApi>(
                "Spiderbuttons.SpecialPowerUtilities"
            );

        if (api is null)
            return;

        try
        {
            api.RegisterPowerCategory(
                ModManifest.UniqueID,
                () => "Wallet Flute & Scepter",
                "TileSheets/tools",
                new Point(32, 0),
                new Point(16, 16)
            );
        }
        catch (Exception ex)
        {
            Monitor.Log(
                $"Couldn't register optional wallet category: {ex.Message}",
                LogLevel.Warn
            );
        }
    }

    // ---------------------------------------------------------
    // SAVE LOADED
    // ---------------------------------------------------------

    private void OnSaveLoaded(
        object? sender,
        SaveLoadedEventArgs e
    )
    {
        ConvertInventoryItems(Game1.player);

        InvalidatePowers();
    }

    // ---------------------------------------------------------
    // INVENTORY CHANGED
    // ---------------------------------------------------------

    private void OnInventoryChanged(
        object? sender,
        InventoryChangedEventArgs e
    )
    {
        if (!Context.IsWorldReady
            || SuppressInventoryConversion
            || e.Player.UniqueMultiplayerID
                != Game1.player.UniqueMultiplayerID)
        {
            return;
        }

        ConvertInventoryItems(e.Player);
    }

    // ---------------------------------------------------------
    // MOVE ITEMS INTO WALLET
    // ---------------------------------------------------------

    private void ConvertInventoryItems(Farmer player)
    {
        bool storedScepter =
            HasWalletItem(player, ScepterWalletFlag);

        bool storedFlute =
            HasWalletItem(player, HorseFluteWalletFlag);

        bool changed = false;

        SuppressInventoryConversion = true;

        try
        {
            for (int i = player.Items.Count - 1; i >= 0; i--)
            {
                Item? item = player.Items[i];

                if (item is null)
                    continue;

                if (IsItem(item, ScepterItemId))
                {
                    player.Items[i] = null;

                    storedScepter = true;

                    changed = true;
                }
                else if (IsItem(item, HorseFluteItemId))
                {
                    player.Items[i] = null;

                    storedFlute = true;

                    changed = true;
                }
            }
        }
        finally
        {
            SuppressInventoryConversion = false;
        }

        if (storedScepter)
        {
            player.modData[ScepterWalletFlag] = "true";
        }

        if (storedFlute)
        {
            player.modData[HorseFluteWalletFlag] = "true";
        }

        if (changed)
        {
            InvalidatePowers();

            Monitor.Log(
                "Moved Return Scepter and/or Horse Flute into wallet.",
                LogLevel.Info
            );
        }
    }

    // ---------------------------------------------------------
    // HOTKEYS
    // ---------------------------------------------------------

    private void OnButtonPressed(
        object? sender,
        ButtonPressedEventArgs e
    )
    {
        if (!Context.IsWorldReady
            || Game1.activeClickableMenu is not null)
        {
            return;
        }

        // RETURN SCEPTER

        if (Config.UseReturnScepterKey.JustPressed())
        {
            Helper.Input.Suppress(e.Button);

            if (HasWalletItem(
                Game1.player,
                ScepterWalletFlag
            ))
            {
                UseReturnScepter();
            }

            return;
        }

        // HORSE FLUTE

        if (Config.UseHorseFluteKey.JustPressed())
        {
            Helper.Input.Suppress(e.Button);

            if (!Game1.player.isRidingHorse()
                && HasWalletItem(
                    Game1.player,
                    HorseFluteWalletFlag
                ))
            {
                UseHorseFlute();
            }
        }
    }

    // ---------------------------------------------------------
    // RETURN SCEPTER
    // ---------------------------------------------------------

    private void UseReturnScepter()
    {
        if (!Context.IsWorldReady
            || Game1.player is null
            || Game1.currentLocation is null)
        {
            return;
        }

        Farmer player = Game1.player;

        if (!player.canMove
            || player.UsingTool
            || player.bathingClothes
            || player.onBridge.Value)
        {
            return;
        }

        try
        {
            Item item =
                ItemRegistry.Create(ScepterItemId);

            if (item is not Wand wand)
            {
                Monitor.Log(
                    $"Unexpected Return Scepter type: {item.GetType().FullName}",
                    LogLevel.Error
                );

                return;
            }

            // Initialize the user required by the delayed vanilla warp.
            // Without this, wandWarpForReal() can throw NullReferenceException.
            wand.lastUser = player;

            // Preserve the original vanilla Return Scepter behavior.
            wand.DoFunction(
                Game1.currentLocation,
                (int)player.Position.X,
                (int)player.Position.Y,
                0,
                player
            );

            Monitor.Log(
                "Return Scepter activated through native Wand behavior.",
                LogLevel.Trace
            );
        }
        catch (Exception ex)
        {
            Monitor.Log(
                $"Couldn't activate Return Scepter: {ex}",
                LogLevel.Error
            );
        }
    }

    // ---------------------------------------------------------
    // HORSE FLUTE
    // ---------------------------------------------------------

    private void UseHorseFlute()
    {
        try
        {
            Item item =
                ItemRegistry.Create(HorseFluteItemId);

            if (item is not StardewValley.Object obj)
            {
                Monitor.Log(
                    $"Unexpected Horse Flute type: {item.GetType().FullName}",
                    LogLevel.Error
                );

                return;
            }

            // Reset any previous auto-mount attempt.
            AutoMountPending = false;

            AutoMountTicks = 0;

            AutoMountAttemptCooldown = 0;

            // Use the game's native Horse Flute behavior.
            if (obj.performUseAction(
                Game1.currentLocation
            ))
            {
                AutoMountPending = true;

                AutoMountTicks = 0;

                AutoMountAttemptCooldown = 0;
            }
        }
        catch (Exception ex)
        {
            Monitor.Log(
                $"Couldn't activate Horse Flute: {ex}",
                LogLevel.Error
            );
        }
    }

    // ---------------------------------------------------------
    // AUTO MOUNT
    // ---------------------------------------------------------

    private void OnUpdateTicked(
        object? sender,
        UpdateTickedEventArgs e
    )
    {
        if (!AutoMountPending || !Context.IsWorldReady)
            return;

        // Mounting has actually completed.
        if (Game1.player.isRidingHorse())
        {
            AutoMountPending = false;

            AutoMountAttemptCooldown = 0;

            return;
        }

        // Prevent the process from running indefinitely.
        if (++AutoMountTicks > 300)
        {
            AutoMountPending = false;

            AutoMountAttemptCooldown = 0;

            return;
        }

        if (Game1.currentLocation is null)
            return;

        // Wait until the player can move again.
        if (!Game1.player.canMove)
            return;

        // Horse Flute animation must be completely finished.
        if (Game1.player.FarmerSprite.PauseForSingleAnimation)
            return;

        // Find the player's own horse in the current location.
        Horse? horse =
            Game1.currentLocation.characters
                .OfType<Horse>()
                .FirstOrDefault(
                    candidate =>
                        candidate.getOwner() == Game1.player
                );

        if (horse is null)
            return;

        // Do not interact again while mounting is in progress,
        // or if the horse is already being ridden.
        if (horse.rider is not null
            || horse.mounting.Value)
        {
            return;
        }

        // The horse must be within interaction range.
        int tileDistanceX =
            Math.Abs(
                Game1.player.getTileX() - horse.getTileX()
            );

        int tileDistanceY =
            Math.Abs(
                Game1.player.getTileY() - horse.getTileY()
            );

        if (tileDistanceX > 1 || tileDistanceY > 1)
            return;

        // Avoid repeatedly requesting the horse interaction.
        if (AutoMountAttemptCooldown > 0)
        {
            AutoMountAttemptCooldown--;

            return;
        }

        // Use the vanilla horse mounting interaction.
        // checkAction() may return true before mounting finishes,
        // so do NOT clear AutoMountPending here.
        horse.checkAction(
            Game1.player,
            Game1.currentLocation
        );

        // Retry later if the asynchronous mount request
        // was rejected or did not complete.
        AutoMountAttemptCooldown = 30;
    }

    // ---------------------------------------------------------
    // POWERS DATA
    // ---------------------------------------------------------

    private void OnAssetRequested(
        object? sender,
        AssetRequestedEventArgs e
    )
    {
        if (!e.NameWithoutLocale.IsEquivalentTo(
            "Data/Powers"
        ))
        {
            return;
        }

        e.Edit(asset =>
        {
            IDictionary<string, PowersData> powers =
                asset.AsDictionary<string, PowersData>().Data;

            // RETURN SCEPTER

            if (!Context.IsWorldReady
                || !HasWalletItem(
                    Game1.player,
                    ScepterWalletFlag
                ))
            {
                powers.Remove(ScepterPowerId);
            }
            else
            {
                powers[ScepterPowerId] = new PowersData
                {
                    DisplayName =
                        ItemRegistry.Create(ScepterItemId).DisplayName,

                    Description =
                        "Return to the entrance of your farmhouse.",

                    TexturePath =
                        "TileSheets/tools",

                    TexturePosition =
                        new Point(32, 0),

                    UnlockedCondition =
                        $"PLAYER_MOD_DATA Current {ScepterWalletFlag} true",

                    CustomFields =
                        GetWalletPowerCustomFields()
                };
            }

            // HORSE FLUTE

            if (!Context.IsWorldReady
                || !HasWalletItem(
                    Game1.player,
                    HorseFluteWalletFlag
                ))
            {
                powers.Remove(HorseFlutePowerId);
            }
            else
            {
                Item flute =
                    ItemRegistry.Create(HorseFluteItemId);

                powers[HorseFlutePowerId] = new PowersData
                {
                    DisplayName = flute.DisplayName,

                    Description =
                        "Summon your horse to your location.",

                    TexturePath =
                        "Maps/springobjects",

                    TexturePosition =
                        new Point(368, 592),

                    UnlockedCondition =
                        $"PLAYER_MOD_DATA Current {HorseFluteWalletFlag} true",

                    CustomFields =
                        GetWalletPowerCustomFields()
                };
            }
        });
    }

    // ---------------------------------------------------------
    // WALLET CATEGORY CUSTOM FIELDS
    // ---------------------------------------------------------

    private Dictionary<string, object>
        GetWalletPowerCustomFields()
    {
        return new Dictionary<string, object>
        {
            ["Spiderbuttons.SpecialPowerUtilities/Tab"] =
                ModManifest.UniqueID
        };
    }

    // ---------------------------------------------------------
    // HELPERS
    // ---------------------------------------------------------

    private static bool IsItem(
        Item item,
        string qualifiedItemId
    )
    {
        return string.Equals(
            item.QualifiedItemId,
            qualifiedItemId,
            StringComparison.OrdinalIgnoreCase
        );
    }

    private static bool HasWalletItem(
        Farmer player,
        string key
    )
    {
        return player.modData.TryGetValue(
            key,
            out string? value
        )
        &&
        string.Equals(
            value,
            "true",
            StringComparison.OrdinalIgnoreCase
        );
    }

    private void InvalidatePowers()
    {
        Helper.GameContent.InvalidateCache(
            "Data/Powers"
        );
    }
}
