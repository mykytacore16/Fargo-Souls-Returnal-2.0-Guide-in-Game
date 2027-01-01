using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

internal static partial class Book
{
	/// <summary>The bag was open when the book was called for a thing: it opens again when the book is closed.</summary>
	private static bool bag;

	/// <summary>
	/// The page of the thing under the mouse, wherever the game shows one: in the bag, in a chest, in a shop, in the windows of other mods.
	/// The same key leads back into the bag. False when there was nothing to show.
	/// </summary>
	internal static bool LookUp()
	{
		if (Main.drawingPlayerChat || Main.editSign || Main.editChest || Main.blockInput || Search.Active || Main.LocalPlayer.dead)
			return false;
		if (Open)
		{
			if (Hover > 0 && Hover != Card)
				ShowCard(Hover);
			else if (bag)
				SetOpen(false);
			else
				return false;
			return true;
		}
		if (Main.HoverItem is not { IsAir: false } item || Lang.GetItemNameValue(item.type).Length == 0)
			return false;
		int type = item.type;
		bool inside = Main.playerInventory, first = !GuidePlayer.Local.Seen("unfolded");
		SetOpen(true);
		// whoever asks for one thing does not want to wait for the cover. The great opening is still to come then
		Settle();
		if (first)
			GuidePlayer.Local.Unmark("unfolded");
		bag = inside;
		if (Card != type)
			trail.Push((Chapter, Card, Spread, Class));
		(Card, Spread, turn, queue, built) = (type, 0, 1, 0, null);
		return true;
	}

	/// <summary>The bag comes back if the book was called from it.</summary>
	private static void Return()
	{
		if (bag && !Main.LocalPlayer.dead)
			Main.playerInventory = true;
		bag = false;
	}

	// ---------- keys ----------
	/// <summary>Which command waits for its new key, null when none does.</summary>
	internal static ModKeybind Listening;
	private static HashSet<string> heldKeys = new();

	private static HashSet<string> Pressed()
	{
		var l = Microsoft.Xna.Framework.Input.Keyboard.GetState().GetPressedKeys().Where(k => k != Keys.None).Select(k => k.ToString()).ToHashSet();
		var m = Microsoft.Xna.Framework.Input.Mouse.GetState();
		foreach (var (state, name) in new[] { (m.MiddleButton, "Mouse3"), (m.XButton1, "Mouse4"), (m.XButton2, "Mouse5") })
			if (state == ButtonState.Pressed)
				l.Add(name);
		return l;
	}

	internal static void Listen(ModKeybind k) => (Listening, heldKeys) = (k, Pressed());

	/// <summary>Takes the first key that is pressed anew. Escape leaves everything as it was.</summary>
	internal static void Hear(HashSet<string> now = null)
	{
		if (Listening == null)
			return;
		now ??= Pressed();
		heldKeys.IntersectWith(now);
		if (now.Except(heldKeys).FirstOrDefault() is not { } key)
			return;
		if (key != nameof(Keys.Escape))
		{
			Assign(Listening, key);
			SoundEngine.PlaySound(SoundID.MenuTick);
		}
		Listening = null;
	}

	/// <summary>Under this name the game keeps the key of a command.</summary>
	private static string Id(ModKeybind k) => k == FargoGuide.Look ? "FargoGuide/LookUp" : "FargoGuide/ToggleBook";

	internal static void Assign(ModKeybind k, string key)
	{
		PlayerInput.CurrentProfile.InputModes[InputMode.Keyboard].KeyStatus[Id(k)] = new List<string> { key };
		PlayerInput.Save();
	}

	/// <summary>Another command that sits on the same key, null when it is free.</summary>
	internal static string Rival(ModKeybind k)
	{
		if (k.GetAssignedKeys(InputMode.Keyboard).FirstOrDefault() is not { } key)
			return null;
		string name = PlayerInput.CurrentProfile.InputModes[InputMode.Keyboard].KeyStatus.Where(q => q.Key != Id(k) && q.Value.Contains(key) && q.Key != "MouseMiddle").Select(q => q.Key).FirstOrDefault(Loaded);
		if (name == null)
			return null;
		int cut = name.IndexOf('/');
		return cut < 0 ? Called(name) : Terraria.Localization.Language.GetTextValue($"Mods.{name[..cut]}.Keybinds.{name[(cut + 1)..]}.DisplayName");
	}
	/// <summary>The command as the menu of the game calls it.</summary>
	private static string Called(string name)
	{
		try
		{
			var row = new Terraria.GameContent.UI.Elements.UIKeybindingListItem(name, InputMode.Keyboard, Color.White);
			return row.GetType().GetMethod("GetFriendlyName", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.Invoke(row, null) is string { Length: > 0 } s ? s : name;
		}
		catch { return name; }
	}

	/// <summary>
	/// The game gives a new command its key only in a fresh profile of controls: with an own profile it stays without one and nobody finds it.
	/// Done once for a character, and only when nothing else uses the key.
	/// </summary>
	internal static void GiveKeys()
	{
		foreach (var (k, key) in new[] { (FargoGuide.Look, "G"), (FargoGuide.Toggle, "N") })
		{
			if (k == null || GuidePlayer.Local.seen.Contains("key:" + key))
				continue;
			GuidePlayer.Local.seen.Add("key:" + key);
			if (k.GetAssignedKeys(InputMode.Keyboard).Count > 0 || PlayerInput.CurrentProfile.InputModes[InputMode.Keyboard].KeyStatus.Any(q => q.Value.Contains(key) && Loaded(q.Key)))
				continue;
			Assign(k, key);
		}
	}
	private static bool Loaded(string name) => name.IndexOf('/') is var cut && (cut < 0 || ModLoader.HasMod(name[..cut]));
}

/// <summary>A command and its key. A click on the key waits for a new one.</summary>
internal class KeyRow : Block
{
	private const float TS = .98f, SS = .80f;
	private readonly string title;
	private readonly List<string> say;
	private readonly ModKeybind key;
	public KeyRow(string title, string say, ModKeybind key, float w)
	{
		(this.title, this.key, W) = (title, key, w);
		this.say = Fit(say, w - 8, SS);
		H = 29 + this.say.Count * SS * 22.5f + 20;
	}
	/// <summary>Where the key itself stands, for the tests.</summary>
	internal float At => Book.Width(title, TS) + 24;
	public override void Draw(float x, float y)
	{
		bool wait = Book.Listening == key;
		if (wait)
			Book.Hear();
		Book.Text(title, x, y, TS, Book.Accent);
		string now = wait ? FargoGuide.T("KeyPress") : Fargo.KeyName(key) ?? FargoGuide.T("SetNoKey");
		float kx = x + At, w = Math.Max(26, Book.Width(now, .90f));
		bool on = Book.In(kx - 10, y - 2, w + 20, 29);
		Book.Text(now, kx + (w - Book.Width(now, .90f)) / 2, y + 1, .90f, wait || on ? Book.Red : Book.Ink);
		Book.Frame(kx - 9, y - 2, w + 18, 27, wait || on ? Book.Red : Book.Accent, 1.9f, 6);
		Text(say, x + 2, y + 28, SS, SS * 22.5f, Book.Faded);
		if (!wait && Book.Rival(key) is { } other)
			Book.Text(FargoGuide.T("KeyBusy", other), x + 2, y + 28 + say.Count * SS * 22.5f, .76f, Swap.Wait);
		if (!on || wait || !Book.Clicked())
			return;
		SoundEngine.PlaySound(SoundID.MenuTick);
		Book.Listen(key);
	}
}
