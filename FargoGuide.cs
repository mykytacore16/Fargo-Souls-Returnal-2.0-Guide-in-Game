using System.Collections.Generic;
using System.ComponentModel;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.ModLoader.IO;
using Terraria.UI;

namespace FargoGuide;

public class FargoGuide : Mod
{
	internal static ModKeybind Toggle, Look;

	public override void Load()
	{
		if (Main.dedServ)
			return;
		Toggle = KeybindLoader.RegisterKeybind(this, "ToggleBook", "N");
		Look = KeybindLoader.RegisterKeybind(this, "LookUp", "G");
	}

	public override void Unload()
	{
		Search.Unload();
		Toggle = Look = null;
		Demos.Unload();
		Book.Forget();
	}

	internal static string T(string key, params object[] args) => Language.GetTextValue("Mods.FargoGuide.UI." + key, args);
	internal static bool Russian => Language.ActiveCulture.LegacyId == (int)GameCulture.CultureName.Russian;
}

public enum Figure { Drawing, Pixels, Hero }

public class GuideConfig : ModConfig
{
	public override ConfigScope Mode => ConfigScope.ClientSide;
	public static GuideConfig Instance => ModContent.GetInstance<GuideConfig>();

	/// <summary>Show every chapter at once instead of one new tab after each victory.</summary>
	[DefaultValue(false)]
	public bool ShowAllChapters { get; set; }

	[DefaultValue(true)]
	public bool ShowButton { get; set; } = true;

	[DefaultValue(120)]
	[Range(60, 140)]
	[Increment(5)]
	[Slider]
	public int BookSize { get; set; } = 120;

	/// <summary>The cover and the sheets turn whenever the book is opened. The tongues around it slide out in any case.</summary>
	[DefaultValue(true)]
	public bool ShowOpening { get; set; } = true;

	/// <summary>A chapter about shortcuts and exploits. It spoils the game a little, so it is off.</summary>
	[DefaultValue(false)]
	public bool ShowTricks { get; set; }

	/// <summary>Who shows the gear before a fight.</summary>
	[DefaultValue(Figure.Drawing)]
	public Figure GearFigure { get; set; } = Figure.Drawing;

	/// <summary>Button position relative to the Boss Checklist button.</summary>
	[DefaultValue(0)]
	[Range(-4000, 4000)]
	public int ButtonX { get; set; }

	[DefaultValue(0)]
	[Range(-4000, 4000)]
	public int ButtonY { get; set; }
}

/// <summary>Remembers, per character and world, which chapters were read and which drawings were already revealed.</summary>
public class GuidePlayer : ModPlayer
{
	internal HashSet<string> seen = new();
	private int timer;

	internal static string Key(string k) => Main.worldID + ":" + k;
	internal static GuidePlayer Local => Main.LocalPlayer.GetModPlayer<GuidePlayer>();
	internal bool Seen(string k) => seen.Contains(Key(k));
	internal void Mark(string k) => seen.Add(Key(k));
	internal void Unmark(string k) => seen.Remove(Key(k));
	/// <summary>A chapter was opened. In Hardmode some of them have new advice, that is remembered apart.</summary>
	internal void Read(string k)
	{
		Mark("open:" + k);
		if (Main.hardMode)
			Mark("hard:" + k);
		Hints.Forget();
	}

	public override void Initialize() => seen = new HashSet<string>();
	public override void SaveData(TagCompound tag) => tag["seen"] = new List<string>(seen);
	public override void LoadData(TagCompound tag) => seen = new HashSet<string>(tag.GetList<string>("seen"));

	public override void OnEnterWorld()
	{
		Book.Reset();
		Collected.Reset();
		ChecklistLink.Forget();
		Branches.Forget();
		Guilds.Forget();
		Book.Classless();
		Crafting.Forget();
		Herald.Forget();
		Book.GiveKeys();
		Hints.Settle(this);
		Hints.Forget();
		// what was beaten before the book appeared is simply shown, without an animation for each boss
		if (!Seen("met"))
		{
			Mark("met");
			foreach (var c in GuideData.Chapters)
				if (Progress.Done(c))
				{
					Mark("open:" + c.k);
				}
		}
	}

	public override void ProcessTriggers(Terraria.GameInput.TriggersSet triggersSet)
	{
		// the key that is being chosen does nothing yet
		if (Book.Listening != null)
			return;
		if (FargoGuide.Look.JustPressed && Book.LookUp())
			return;
		if (FargoGuide.Toggle.JustPressed)
			Book.SetOpen(!Book.Open);
	}

	public override void SetControls()
	{
		if (!Book.Open || Player.whoAmI != Main.myPlayer)
			return;
		if (Player.controlInv && Book.Listening != null)
			Player.releaseInventory = false;
		else if (Player.controlInv)
		{
			Book.SetOpen(false);
			Player.releaseInventory = false;
		}
	}

	public override void PostUpdate()
	{
		if (Player.whoAmI != Main.myPlayer || Main.dedServ)
			return;
		if (Book.Open && Player.dead)
			Book.SetOpen(false);
		Book.Prepare();
		if (++timer < 60)
			return;
		timer = 0;
		Herald.Look();
	}
}

public class GuideSystem : ModSystem
{
	public override void PostSetupRecipes()
	{
		if (!Main.dedServ)
		{
			RoadMap.Load(Mod);
			GuideData.Load(Mod);
			Armory.Load(Mod);
			Farms.Load(Mod);
			Art.Load(Mod);
			Info.Load(Mod);
			Search.Load(Mod);
			Origin.Load(Mod);
			About.Load(Mod);
			Demos.Load(Mod);
			Doodle.Load(Mod);
			Book.LoadInks(Mod);
			Measure.Load(Mod);
			Studio.Warm(Mod.Code);
			Main.OnPreDraw += Book.Prepaint;
		}
	}

	public override void Unload() => Main.OnPreDraw -= Book.Prepaint;

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		// below Recipe Browser, so that its window opens on top of the book
		int i = layers.FindIndex(l => l.Name == "RecipeBrowser: UI");
		if (i < 0)
			i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
		if (i >= 0)
			layers.Insert(i, new LegacyGameInterfaceLayer("FargoGuide: Book", () => { Book.Draw(Main.spriteBatch); return true; }, InterfaceScaleType.UI));
	}

	public override void PreSaveAndQuit() => Book.SetOpen(false, false);
}

/// <summary>Adds "where to get it" to the tooltip of the item under the mouse in the book.</summary>
public class GuideTooltip : GlobalItem
{
	internal static int Type;
	internal static List<string> Lines = new();
	internal static ulong Frame;

	public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
	{
		if (item.type != Type || Main.GameUpdateCount - Frame > 1)
			return;
		int n = 0;
		foreach (string l in Lines)
			tooltips.Add(new TooltipLine(Mod, "Guide" + n++, l) { OverrideColor = n == 1 ? new Color(255, 190, 215) : new Color(190, 175, 185) });
	}
}
