using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

internal static partial class Lore
{
	/// <summary>The page with everything that can be set.</summary>
	public const int Settings = Index + 950;
}

internal static partial class Book
{
	private static float cogY = -47;

	/// <summary>A tongue beside the cross: all settings of the mod on a page of the book. A second click leads back. It is blue, for it is no class.</summary>
	private static void Cog()
	{
		const float x = 856, w = 50;
		bool here = Card == global::FargoGuide.Lore.Settings, on = In(x, -40, w, 44);
		Glide(ref cogY, here ? -44 : on ? -42 : -35, .25f);
		Crisp(() =>
		{
			Flap("TabUp", x, cogY, w, 64, Color.Lerp(new Color(132, 182, 214), Color.White, here ? .30f : on ? .22f : 0), here);
			// in the middle of what is seen above the book, the room around it is the same on all sides
			Medal("Cog", x + w / 2, cogY / 2 + 2.5f, Color.White);
		});
		if (!on)
			return;
		HoverText = FargoGuide.T("Settings");
		if (!Clicked())
			return;
		SoundEngine.PlaySound(SoundID.MenuTick);
		if (here)
			Back();
		else
			ShowCard(global::FargoGuide.Lore.Settings);
	}
}

/// <summary>One setting with a few possibilities: the chosen one is circled by the pen.</summary>
internal class Choice : Block
{
	private const float TS = .98f, OS = .90f, SS = .80f;
	private readonly string title;
	private readonly List<string> say;
	private readonly string[] options;
	private readonly Func<int> get;
	private readonly Action<int> set;
	private readonly (float x, float y, float w)[] at;
	public Choice(string title, string say, string[] options, Func<int> get, Action<int> set, float w)
	{
		(this.title, this.options, this.get, this.set, W) = (title, options, get, set, w);
		this.say = Fit(say, w - 8, SS);
		at = new (float, float, float)[options.Length];
		float x = 12, y = 25 + this.say.Count * SS * 22.5f + 6;
		for (int i = 0; i < options.Length; i++)
		{
			float z = Book.Width(options[i], OS);
			if (x + z > w && i > 0)
				(x, y) = (12, y + 33);
			at[i] = (x, y, z);
			x += z + 34;
		}
		H = y + 36;
	}
	public override void Draw(float x, float y)
	{
		Book.Text(title, x, y, TS, Book.Accent);
		Text(say, x + 2, y + 25, SS, SS * 22.5f, Book.Faded);
		int now = get();
		for (int i = 0; i < options.Length; i++)
		{
			var (ox, oy, w) = at[i];
			bool on = Book.In(x + ox - 10, y + oy - 3, w + 20, 29);
			Book.Text(options[i], x + ox, y + oy, OS, on ? Book.Red : i == now ? Book.Ink : Book.Faded);
			if (i == now)
				Book.Frame(x + ox - 9, y + oy - 3, w + 18, 27, Book.Accent, 1.9f, i + 3);
			else if (on)
				Book.Under(x + ox, y + oy + 22, w, Book.Red * .7f, 1.3f, i);
			if (on && i != now && Book.Clicked())
			{
				SoundEngine.PlaySound(SoundID.MenuTick);
				set(i);
			}
		}
	}
}

/// <summary>A number between two signs: less and more.</summary>
internal class Amount : Block
{
	private readonly string title, unit;
	private readonly List<string> say;
	private readonly Func<int> get;
	private readonly Action<int> set;
	private readonly int step;
	public Amount(string title, string say, string unit, int step, Func<int> get, Action<int> set, float w)
	{
		(this.title, this.unit, this.step, this.get, this.set, W) = (title, unit, step, get, set, w);
		this.say = Fit(say, w - 8, .80f);
		H = 25 + this.say.Count * 18 + 40;
	}
	public override void Draw(float x, float y)
	{
		Book.Text(title, x, y, .98f, Book.Accent);
		Text(say, x + 2, y + 25, .80f, 18, Book.Faded);
		y += 25 + say.Count * 18 + 5;
		string now = get() + unit;
		float w = Math.Max(64, Book.Width(now, 1));
		Sign(x + 12, y, false, -step);
		Book.Text(now, x + 52 + (w - Book.Width(now, 1)) / 2, y + 1, 1, Book.Ink);
		Sign(x + 64 + w, y, true, step);
	}
	private void Sign(float x, float y, bool more, int by)
	{
		bool on = Book.In(x - 3, y - 3, 32, 32);
		var c = on ? Book.Red : Book.Ink;
		Book.Frame(x, y, 26, 26, c, 1.9f, more ? 5 : 8);
		Book.Line(new[] { new Vector2(x + 6, y + 13), new Vector2(x + 20, y + 13) }, c, 2.4f, 3, .2f);
		if (more)
			Book.Line(new[] { new Vector2(x + 13, y + 6), new Vector2(x + 13, y + 20) }, c, 2.4f, 4, .2f);
		if (!on || !Book.Clicked())
			return;
		SoundEngine.PlaySound(SoundID.MenuTick);
		set(by);
	}
}

internal static partial class Pages
{
	/// <summary>The same settings as in the menu of the game, every change is kept at once.</summary>
	public static List<Page> Options()
	{
		Start("contents");
		dense = false;
		var c = GuideConfig.Instance;
		static void Keep(Action<GuideConfig> change)
		{
			var q = GuideConfig.Instance;
			change(q);
			q.SaveChanges(null, null, true, false);
			Book.Fresh();
		}
		string T(string k) => FargoGuide.T(k);
		string[] no = { T("SetNo"), T("SetYes") };
		void Side(string title, int seed, params Block[] l)
		{
			New(0);
			var h = new Heading(title, .62f, seed);
			Put(h, 14, 0);
			float y = h.H + 12;
			foreach (var b in l)
			{
				Put(b, 8, y);
				y += b.H + 10;
			}
			sheet.Mark(0, 0, Page.Width, Math.Min(Page.Height, y));
		}
		const float w = 418;
		Side(T("Settings"), 9,
			new Choice(T("SetOpening"), T("SetOpeningSay"), new[] { T("SetFan"), T("SetPlain") }, () => c.ShowOpening ? 0 : 1, i => Keep(q => q.ShowOpening = i == 0), w),
			new Amount(T("SetSize"), T("SetSizeSay"), "%", 5, () => c.BookSize, by => Keep(q => q.BookSize = Math.Clamp(q.BookSize + by, 60, 140)), w),
			new Choice(T("SetFigure"), T("SetFigureSay"), new[] { T("SetDrawing"), T("SetPixels"), T("SetHero") }, () => (int)c.GearFigure, i => Keep(q => q.GearFigure = (Figure)i), w),
			new Command(T("SetDefault"), () => Keep(q => (q.ShowOpening, q.BookSize, q.GearFigure, q.ShowAllChapters, q.ShowTricks, q.ShowButton, q.ButtonX, q.ButtonY) = (true, 120, Figure.Drawing, false, false, true, 0, 0)), 380));
		var keys = FargoGuide.Toggle?.GetAssignedKeys();
		Side(T("SetShown"), 4,
			new Choice(T("ShowAll"), T("SetAllSay"), no, () => c.ShowAllChapters ? 1 : 0, i => Keep(q => q.ShowAllChapters = i == 1), w),
			new Choice(T("SetTricks"), T("SetTricksSay"), no, () => c.ShowTricks ? 1 : 0, i => Keep(q => q.ShowTricks = i == 1), w),
			new Choice(T("SetButton"), T("SetButtonSay"), no, () => c.ShowButton ? 1 : 0, i => Keep(q => q.ShowButton = i == 1), w),
			new Command(T("SetButtonHome"), () => Keep(q => (q.ButtonX, q.ButtonY) = (0, 0)), 380),
			new TextBlock(FargoGuide.T("SetKey", keys is { Count: > 0 } ? string.Join(", ", keys) : T("SetNoKey")), .88f, Book.Faded, w));
		return End();
	}
}
