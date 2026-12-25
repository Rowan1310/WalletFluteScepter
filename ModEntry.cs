using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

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

    private const string HorseFluteIconAsset =
        "Mods/Rowan1310.WalletFluteScepter/HorseFlutePower";

    private ModConfig Config = new();

    private bool SuppressInventoryConversion;

    private bool AutoMountPending;

    private int AutoMountTicks;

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
        try
        {
            Item item =
                ItemRegistry.Create(ScepterItemId);

            if (item is StardewValley.Object obj)
            {
                obj.performUseAction(
                    Game1.currentLocation
                );

                return;
            }

            if (item is Tool tool)
            {
                tool.DoFunction(
                    Game1.currentLocation,
                    (int)Game1.player.Position.X,
                    (int)Game1.player.Position.Y,
                    0,
                    Game1.player
                );

                return;
            }

            Monitor.Log(
                $"Unexpected Return Scepter type: {item.GetType().FullName}",
                LogLevel.Error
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

            if (obj.performUseAction(
                Game1.currentLocation
            ))
            {
                AutoMountPending = true;

                AutoMountTicks = 0;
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

        if (Game1.player.isRidingHorse())
        {
            AutoMountPending = false;

            return;
        }

        if (++AutoMountTicks > 300)
        {
            AutoMountPending = false;

            return;
        }

        if (!Game1.player.canMove
            || Game1.currentLocation is null)
        {
            return;
        }

        Horse? horse =
            Game1.currentLocation.characters
                .OfType<Horse>()
                .FirstOrDefault(
                    candidate =>
                        candidate.getOwner() == Game1.player
                );

        if (horse is null)
            return;

        // Use vanilla horse interaction.
        // This should preserve normal mounting behavior.

        if (Math.Abs(
                Game1.player.getTileX() - horse.getTileX()
            ) <= 1
            &&
            Math.Abs(
                Game1.player.getTileY() - horse.getTileY()
            ) <= 1
            &&
            horse.checkAction(
                Game1.player,
                Game1.currentLocation
            ))
        {
            AutoMountPending = false;
        }
    }

    // ---------------------------------------------------------
    // POWERS DATA
    // ---------------------------------------------------------

    private void OnAssetRequested(
        object? sender,
        AssetRequestedEventArgs e
    )
    {
        if (e.NameWithoutLocale.IsEquivalentTo(
            HorseFluteIconAsset
        ))
        {
            e.LoadFrom(
                CreateHorseFlutePowerIcon,
                AssetLoadPriority.Exclusive
            );

            return;
        }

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
                        HorseFluteIconAsset,

                    TexturePosition =
                        Point.Zero,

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
    // HORSE FLUTE ICON
    // ---------------------------------------------------------

    private Texture2D CreateHorseFlutePowerIcon()
    {
        const int renderSize = 64;

        const int iconSize = 16;

        GraphicsDevice graphicsDevice =
            Game1.graphics.GraphicsDevice;

        RenderTargetBinding[] previousTargets =
            graphicsDevice.GetRenderTargets();

        RenderTarget2D inventoryRender = new(
            graphicsDevice,
            renderSize,
            renderSize,
            false,
            SurfaceFormat.Color,
            DepthFormat.None
        );

        RenderTarget2D powerIcon = new(
            graphicsDevice,
            iconSize,
            iconSize,
            false,
            SurfaceFormat.Color,
            DepthFormat.None
        );

        try
        {
            Item item =
                ItemRegistry.Create(HorseFluteItemId);

            graphicsDevice.SetRenderTarget(
                inventoryRender
            );

            graphicsDevice.Clear(Color.Transparent);

            using (SpriteBatch spriteBatch =
                new(graphicsDevice))
            {
                spriteBatch.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.PointClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone
                );

                item.drawInMenu(
                    spriteBatch,
                    Vector2.Zero,
                    1f,
                    1f,
                    0.89f,
                    StackDrawType.Hide,
                    Color.White,
                    drawShadow: true
                );

                spriteBatch.End();
            }

            graphicsDevice.SetRenderTarget(powerIcon);

            graphicsDevice.Clear(Color.Transparent);

            using (SpriteBatch spriteBatch =
                new(graphicsDevice))
            {
                spriteBatch.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.PointClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone
                );

                spriteBatch.Draw(
                    inventoryRender,
                    new Rectangle(
                        0,
                        0,
                        iconSize,
                        iconSize
                    ),
                    new Rectangle(
                        0,
                        0,
                        renderSize,
                        renderSize
                    ),
                    Color.White
                );

                spriteBatch.End();
            }

            return powerIcon;
        }
        finally
        {
            graphicsDevice.SetRenderTargets(
                previousTargets
            );

            inventoryRender.Dispose();
        }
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