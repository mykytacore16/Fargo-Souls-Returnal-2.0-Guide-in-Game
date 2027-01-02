using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace FargoGuide;

/// <summary>The open book: input, tabs, page turning and the drawing helpers used by the page blocks. All positions are in "book units", 1000 x 620.</summary>
internal static partial class Book
{
	public const float W = 1000, H = 620;
	public static readonly Color Ink = new(62, 34, 28), Faded = new(118, 82, 62), Red = new(150, 38, 44), Green = new(38, 104, 56), Teal = new(16, 100, 92);

	public static bool Open { get; private set; }
	/// <summary>Chapter index, -1 is the table of contents.</summary>
	public static int Chapter = -1;
	public static int Spread;
	/// <summary>null shows items of every class.</summary>
	public static string Class;
	private static string[] classes;
	/// <summary>The classes of the game, then those that other mods have brought.</summary>
	public static string[] Classes => classes ??= new[] { null, "melee", "ranged", "magic", "summon" }.Concat(Guilds.All.Select(g => g.Key)).ToArray();
	internal static void Classless() => (classes, Class) = (null, null);

	/// <summary>Where the reader came from by links, the last page on top.</summary>
	private static readonly Stack<(int chapter, int card, int spread, string cls)> trail = new();
	/// <summary>0: the chapter itself. Otherwise an item, a creature with a minus, or a place (see Wild).</summary>
	private static int Card;
	private static List<Page> pages = new();
	private static string built;
	private static float turn = 1;
	private static int turnDir = 1;
	private static bool dragging;
	private static Vector2 dragFrom;
	private static bool fresh = true;

	internal static SpriteBatch Sb;
	internal static float K = 1;
	internal static Vector2 O;
	internal static float Alpha = 1;
	internal static bool Mouse;
	internal static int Hover;
	internal static List<string> HoverLines = new();
	internal static string HoverText;
	private static bool click, rclick;

	private static readonly Dictionary<string, Asset<Texture2D>> tex = new();
	/// <summary>Frees everything that was read from the small files.</summary>
	public static void Forget()
	{
		tex.Clear();
		readers.Clear();
		Studio.Clear();
		DropLeaves();
	}
	public static Texture2D Tex(string n)
	{
		if (tex.TryGetValue(n, out var a))
			return a.Value;
		return (tex[n] = ModContent.Request<Texture2D>("FargoGuide/Assets/" + n, AssetRequestMode.ImmediateLoad)).Value;
	}

	public static void Reset()
	{
		Open = false;
		fresh = true;
		ready = 0;
		trail.Clear();
		Card = 0;
		built = null;
	}

	public static void SetOpen(bool open, bool sound = true)
	{
		if (open == Open)
			return;
		Open = open;
		if (sound)
			SoundEngine.PlaySound(open ? SoundID.MenuOpen : SoundID.MenuClose);
		Search.Close();
		Listening = null;
		if (!open)
		{
			Return();
			return;
		}
		bag = false;
		Main.playerInventory = false;
		ChecklistLink.Close();
		(opening, drawer, unrolled) = (Covering, 0, 0);
		(turn, queue) = (1, 0);
		asked = 0;
		// the pages made in advance are still right if nobody was beaten since then
		beaten = GuideData.Chapters.Count(Progress.Done);
		Collected.Reset();
		// things were made while the book was closed: they leave the list
		if (Class != null)
			built = null;
		if (Card == 0 && Chapter >= 0)
			GuidePlayer.Local.Read(GuideData.Chapters[Chapter].k);
		if (fresh)
		{
			fresh = false;
			Chapter = CurrentChapter();
			Spread = 0;
		}
		// the first time the whole book opens before the eyes, at the way that lies ahead
		if (Curtain())
		{
			(Chapter, Card, Spread, built) = (-1, 0, 0, null);
			trail.Clear();
		}
	}

	/// <summary>The chapter that is worth reading now.</summary>
	public static int CurrentChapter() => Math.Clamp(Progress.Next(), 0, Progress.Top());

	public static void Go(int chapter, int spread = 0, int dir = 0)
	{
		if (chapter >= 0 && !Progress.Unlocked(chapter))
			return;
		// a class belongs to a boss and a shelf to the workshop
		if (Class != null && Crafting.Is(Class) != (chapter == Crafting.Chapter))
			Class = null;
		int far = Math.Abs(chapter - Chapter);
		Flip(dir != 0 ? dir : chapter >= Chapter ? 1 : -1, dir != 0 ? 1 : 2 + far / 6);
		Chapter = chapter;
		trail.Clear();
		Card = 0;
		built = null;
		Build();
		Spread = spread < 0 ? Spreads - 1 : spread;
	}

	/// <summary>From a list to the first tab: who the boss is comes before what to wear.</summary>
	public static void Lead2(int chapter)
	{
		if (chapter < 0 || Progress.Unlocked(chapter))
			Class = null;
		Go(chapter);
	}

	/// <summary>A shelf of the workshop, null opens its first page.</summary>
	public static void OpenShelf(string shelf)
	{
		if (Card == 0 && Chapter == Crafting.Chapter && Class == shelf && Spread == 0)
			return;
		Take(shelf, 0, Chapter != Crafting.Chapter ? Crafting.Chapter > Chapter ? 1 : -1 : Card != 0 || Crafting.Shelves.IndexOf(shelf) < Crafting.Shelves.IndexOf(Class) ? -1 : 1, 2);
	}
	private static void Take(string shelf, int spread, int dir, int leaves)
	{
		Flip(dir, leaves);
		trail.Clear();
		(Chapter, Card, Class, built) = (Crafting.Chapter, 0, shelf, null);
		Build();
		Spread = spread < 0 ? Spreads - 1 : spread;
	}

	/// <summary>Opens a chapter by a link: the way back is remembered.</summary>
	public static void Jump(int chapter)
	{
		if (chapter >= 0 && !Progress.Unlocked(chapter) || Card == 0 && chapter == Chapter && Class == null)
			return;
		trail.Push((Chapter, Card, Spread, Class));
		Flip(chapter >= Chapter && Card == 0 ? 1 : -1, 6);
		Chapter = chapter;
		Card = 0;
		Spread = 0;
		// a list or a link leads to the boss himself, the gear is one click farther
		Class = null;
		built = null;
	}

	private static int seek = -1;
	/// <summary>Opens a chapter of the handbook at the page with this lesson.</summary>
	public static void Jump(int chapter, int lesson)
	{
		if (Card == 0 && chapter == Chapter)
			Found(lesson);
		else
		{
			Jump(chapter);
			seek = lesson;
		}
	}
	private static void Found(int lesson)
	{
		int p = pages.FindIndex(q => q.Blocks.Any(b => b.b.LessonNo == lesson));
		if (p >= 0 && p / 2 != Spread)
			Spread = p / 2;
	}

	/// <summary>Opens the page of an item, of a creature (with a minus) or of a place.</summary>
	public static void ShowCard(int page)
	{
		if (Card == page)
			return;
		trail.Push((Chapter, Card, Spread, Class));
		// the encyclopedia is at the end of the book, so from a chapter it is a long way there
		Flip(Card == 0 || Order(page) > Order(Card) ? 1 : -1, page > 0 && page < Wild.Lands ? 3 : Card == 0 ? 7 : 5);
		Card = page;
		Spread = 0;
		built = null;
	}

	private static long Order(int page) => page >= Wild.Lands ? page - 30_000_000L : page < 0 ? -page : page + 100_000L;

	public static void Back()
	{
		if (trail.Count == 0)
			return;
		bool far = Card < 0 || Card >= Wild.Lands || Card == 0;
		var (chapter, card, spread, cls) = trail.Pop();
		Flip(-1, far ? 6 : 3);
		(Chapter, Card, Class) = (chapter, card, cls);
		built = null;
		Build();
		Spread = Math.Clamp(spread, 0, Spreads - 1);
	}

	public static int Spreads => Math.Max(1, (pages.Count + 1) / 2);

	/// <summary>Pages that were asked for while one was still in the air. They follow at once and faster, none is cut short.</summary>
	private static int queue;
	public static void Turn(int d)
	{
		if (turn < 1)
		{
			queue = Math.Clamp(queue + d, -3, 3);
			return;
		}
		int s = Spread + d;
		if (s >= 0 && s < Spreads)
		{
			Flip(d, 1);
			Spread = s;
		}
		else if (Card != 0)
		{
			if (d < 0)
				Back();
		}
		else if (Chapter == Crafting.Chapter && Crafting.Beside(Class, d, out var shelf))
			// the shelves follow each other like chapters
			Take(shelf, d > 0 ? 0 : -1, d, 1);
		else if (d > 0 && Neighbour(1) is var n and >= 0)
			Go(n, 0, 1);
		else if (d < 0 && Chapter >= 0)
		{
			if (Neighbour(-1) is var p && p >= 0 && p == Crafting.Chapter)
				Take(Crafting.Shelves[^1], -1, -1, 1);
			else
				Go(p, -1, -1);
		}
	}

	private static readonly HashSet<Keys> held = new();
	/// <summary>A key that has just gone down. Every press counts once, however often the game paints before its next update. To be asked in every frame.</summary>
	private static bool Struck(Keys k)
	{
		if (Main.keyState.IsKeyDown(k))
			return held.Add(k) && Main.oldKeyState.IsKeyUp(k);
		held.Remove(k);
		return false;
	}

	private static int rolled;
	private static uint rolledAt;
	/// <summary>One notch of the wheel is one spread, and the wheel never leaves the chapter: other chapters are opened by the lists, the arrows and the keys.</summary>
	private static void Roll(int wheel)
	{
		// a touchpad sends a notch in many small parts
		if (rolled * wheel < 0 || Main.GameUpdateCount - rolledAt > 30)
			rolled = 0;
		rolledAt = Main.GameUpdateCount;
		rolled += wheel;
		if (Math.Abs(rolled) < 120)
			return;
		int d = rolled < 0 ? 1 : -1;
		rolled = 0;
		if (Spread + d < 0 || Spread + d >= Spreads)
			return;
		if (turn < 1)
		{
			queue = d;
			return;
		}
		queue = 0;
		Turn(d);
	}

	/// <summary>The first tab tells about the boss, every other about the gear of one class. From the page of a thing they lead back to the chapter.</summary>
	internal static void Choose(int i)
	{
		if (Card == global::FargoGuide.Lore.Settings && trail.Count > 0)
			trail.Pop();
		else if (Card != 0)
			trail.Push((Chapter, Card, Spread, Class));
		else if (Classes[i] == Class && Spread == 0)
			return;
		Flip(Card != 0 || Array.IndexOf(Classes, Class) >= i ? -1 : 1, 2);
		(Card, Class, Spread) = (0, Classes[i], 0);
		built = null;
	}

	/// <summary>The sign of a class.</summary>
	internal static void Emblem(string cls, float cx, float cy, float size) => Drawn(cls ?? "all", cx, cy, size, Color.White);

	/// <summary>Next or previous open chapter in the order of the menu, -1 if there is none.</summary>
	private static int Neighbour(int d)
	{
		var l = Chapter >= GuideData.Handbook && Chapter < GuideData.Souls ? Handbook
			: Chapter >= GuideData.Souls ? GuideData.Menu[3].Concat(GuideData.Menu[4]).ToList() : GuideData.Menu[0].Concat(GuideData.Menu[1]).Concat(GuideData.Menu[2]).ToList();
		for (int i = l.IndexOf(Chapter) + d; i >= 0 && i < l.Count; i += d)
			if (Progress.Unlocked(l[i]))
				return l[i];
		return -1;
	}

	private static int asked, beaten;
	private static (int, int, string) shown;
	private static void Build()
	{
		// what else may change is looked at several times a second, not in every frame
		if (built != null && shown == (Chapter, Card, Class) && ++asked % 12 != 1)
			return;
		shown = (Chapter, Card, Class);
		var tint = Tint(Card != 0 ? Pages.Mood(Card) : Chapter >= 0 ? GuideData.Chapters[Chapter].k : "");
		Paint = tint;
		Accent = Color.Lerp(tint, new Color(52, 22, 26), .52f);
		string key = $"{beaten}|{Chapter}|{Card}|{Class}|{Progress.Top()}|{GuideConfig.Instance.ShowAllChapters}{GuideConfig.Instance.ShowTricks}|{Terraria.Localization.Language.ActiveCulture.Name}|{Progress.Eternity}|{Main.GameMode}|{(Card == 0 && Chapter == Crafting.Chapter ? Crafting.Stamp() : 0)}|{(Card == 0 && Chapter >= 0 && GuideData.Chapters[Chapter].k == "g_arena" ? ArenaKind.Key : "")}|{Rest:0.000}|{Main.UIScale:0.000}|{(Chapter >= 0 ? GuideData.Chapters[Chapter].b.Count(Progress.Down) : 0)}";
		if (key == built)
			return;
		built = key;
		// everything is measured at the size of the open book, also while it is still growing into view: otherwise a chapter would look different the next time
		float now = K;
		K = Rest;
		pages = Lore.Is(Card) ? Lore.Build(Card) : Card == Wild.Index ? Pages.Lands() : Card >= Wild.Lands ? Pages.Land(Wild.Name(Card)) : Card < 0 ? Pages.Beast(-Card) : Card != 0 ? Pages.Card(Card) : Chapter < 0 ? Pages.Contents() : Pages.Chapter(GuideData.Chapters[Chapter]);
		K = now;
		Spread = Math.Clamp(Spread, 0, Spreads - 1);
		if (seek >= 0)
			Found(seek);
		seek = -1;
	}

	private static void Fit() => Rest = Math.Min(GuideConfig.Instance.BookSize / 100f, Math.Min(Main.screenWidth / (W + 120), Main.screenHeight / (H + 110)));

	private static int ready;
	/// <summary>Shortly after the world is entered, a little in every moment: colours, pictures and the first pages, so that the book opens at once.</summary>
	public static void Prepare()
	{
		if (Open || GuideData.Chapters.Count == 0)
			return;
		int n = ready++ - 150;
		string[] own = { "Pixel", "Book", "Shadow", "Tab", "Tab9", "Tab10", "Tab11", "Tab12", "Tab13", "Tab14", "Tab15", "TabLong", "Pill", "Back", "BackDown", "Bend", "TabUp", "Frame", "TabDown", "Board", "Sheet", "Row", "Bead", "Lens", "Turn", "TurnOn", "Gold", "GoldOn", "Hint", "Done", "Fold", "Ribbon", "Cover", "Inner", "Cross", "Cog", "Close", "Ask", "Check", "Hammer", "Tape", "Note", "Card", "Blot0", "Blot1", "Blot2", "Cup", "Drops" };
		if (n < 0)
			return;
		if (n < own.Length)
			Tex(own[n]);
		else if (n < own.Length + GuideData.Chapters.Count)
		{
			var c = GuideData.Chapters[n - own.Length];
			Tint(c.k);
			Symbol(c.k);
		}
		else if (n == own.Length + GuideData.Chapters.Count && fresh)
		{
			fresh = false;
			Chapter = CurrentChapter();
			Spread = 0;
			Fit();
			beaten = GuideData.Chapters.Count(Progress.Done);
			Build();
			Ahead();
		}
	}

	private static List<Page> aheadOf;
	private static int aheadAt;
	/// <summary>Drawings of this spread and of both beside it are begun before anybody turns to them.</summary>
	private static void Ahead()
	{
		if (aheadOf == pages && aheadAt == Spread)
		{
			// one more spread of the chapter in every quiet frame
			if (turn >= 1)
				Pages.Finish(999, 1);
			return;
		}
		(aheadOf, aheadAt) = (pages, Spread);
		Pages.Finish(Spread + 1);
		foreach (int s in new[] { 0, 1, -1, 2 })
			for (int n = (Spread + s) * 2; n < (Spread + s) * 2 + 2; n++)
				if (n >= 0 && n < pages.Count)
					foreach (var (b, _, _) in pages[n].Blocks)
						b.Soon();
	}

	// ---------- drawing helpers ----------
	public static Vector2 P(float x, float y)
	{
		if (Th == 0)
			return O + new Vector2(x, y) * K;
		float dx = x - Pivot.X, dy = y - Pivot.Y, c = MathF.Cos(Th), s = MathF.Sin(Th);
		return O + (Pivot + new Vector2(dx * c - dy * s, dx * s + dy * c)) * K;
	}
	public static Vector2 PR(float x, float y) { var p = P(x, y); return new((int)p.X, (int)p.Y); }
	public static bool In(float x, float y, float w, float h)
	{
		if (!Mouse)
			return false;
		var a = P(x, y);
		return Main.mouseX >= a.X && Main.mouseX < a.X + w * K && Main.mouseY >= a.Y && Main.mouseY < a.Y + h * K;
	}

	public static void Img(Texture2D t, float x, float y, float w, float h, Color c, Rectangle? src = null, SpriteEffects fx = SpriteEffects.None)
	{
		var s = src ?? t.Bounds;
		Sb.Draw(t, P(x, y), s, c * Alpha, Th, Vector2.Zero, new Vector2(w * K / s.Width, h * K / s.Height), fx, 0);
	}

	public static DynamicSpriteFont Font => FontAssets.MouseText.Value;
	public static DynamicSpriteFont Big => FontAssets.DeathText.Value;
	public static float Width(string s, float scale, bool big = false) => (big ? Big : Font).MeasureString(s).X * scale;

	public static void Text(string s, float x, float y, float scale, Color c, bool big = false)
		=> DynamicSpriteFontExtensionMethods.DrawString(Sb, big ? Big : Font, s, PR(x, y), c * Alpha, Th, Vector2.Zero, scale * K, SpriteEffects.None, 0);

	/// <summary>A long double name may be divided after its hyphen, but only when it does not fit into a line.</summary>
	private static IEnumerable<string> Pieces(string w, float width, float scale, bool big)
	{
		int i = w.Length < 4 ? -1 : w.IndexOf('-', 1);
		if (i < 0 || i > w.Length - 3 || Width(w, scale, big) <= width)
			return new[] { w };
		return new[] { w[..(i + 1)] }.Concat(Pieces(w[(i + 1)..], width, scale, big));
	}

	public static List<string> Wrap(string text, float width, float scale, bool big = false)
	{
		var res = new List<string>();
		foreach (string par in text.Split('\n'))
		{
			string line = "";
			foreach (string w in Words(par, width, scale, big).SelectMany(q => Pieces(q, width, scale, big)))
			{
				string t = line.Length == 0 ? w : line + " " + w;
				if (line.Length > 0 && Width(t, scale, big) > width)
				{
					res.Add(line);
					line = w;
				}
				else
					line = t;
			}
			res.Add(line);
		}
		return res;
	}

	private static ulong countFrame;
	private static readonly Dictionary<int, int> owned = new();
	/// <summary>How many of these the player has in the inventory and personal storages.</summary>
	public static int Owned(int type)
	{
		if (Main.GameUpdateCount - countFrame > 30 || owned.Count == 0)
		{
			countFrame = Main.GameUpdateCount;
			owned.Clear();
			owned[0] = 0;
			var pl = Main.LocalPlayer;
			void Add(Item[] l) { foreach (var i in l) if (i != null && !i.IsAir) owned[i.type] = owned.GetValueOrDefault(i.type) + i.stack; }
			Add(pl.inventory); Add(pl.armor); Add(pl.bank.item); Add(pl.bank2.item); Add(pl.bank3.item); Add(pl.bank4.item);
		}
		return owned.GetValueOrDefault(type) + Collected.Stored(type);
	}

	/// <summary>Everything in the bags and storages with its number.</summary>
	internal static IEnumerable<(int type, int n)> Bags()
	{
		_ = Owned(0);
		return owned.Keys.Concat(Collected.Kept).Distinct().ToList().Select(t => (t, Owned(t)));
	}

	public static bool CanCraft(int type)
	{
		foreach (var r in GuideData.Recipes(type))
			if (r.requiredItem.All(q => GuideData.Variants(r, q.type).Sum(Owned) >= q.stack))
				return true;
		return false;
	}

	private static void Point(int type, string note, int variants, string first = null)
	{
		Hover = type;
		HoverLines.Clear();
		if (variants > 1)
			HoverLines.Add(FargoGuide.T("AnyOf", variants));
		if (note != null)
			HoverLines.Add(note);
		if (first != null)
			HoverLines.Add(first);
		var got = Collected.State(type);
		if (got != Got.No)
			HoverLines.Add(FargoGuide.T(got == Got.Now ? "Have" : got == Got.Before ? "HadBefore" : "CanCraft"));
		if (GuideData.ByType.TryGetValue(type, out var e))
			foreach (string l in e.Lines.Take(4))
				HoverLines.Add(l);
		else if (note == null && GuideData.Source(type) is { } src)
			HoverLines.Add(src);
		HoverLines.Add(FargoGuide.T(ModLoader.HasMod("RecipeBrowser") ? "ClickHint" : "ClickHintNoBrowser"));
	}

	internal static int RecipeType;

	public static bool Clicked(bool consume = true)
	{
		if (!click)
			return false;
		if (consume)
			click = false;
		return true;
	}

	// ---------- frame ----------
	public static void Draw(SpriteBatch sb)
	{
		Sb = sb;
		Alpha = 1;
		if (GuideData.Chapters.Count == 0 || Main.gameMenu)
			return;
		if (!Open)
		{
			Button();
			return;
		}
		if (ChecklistLink.Open || Main.playerInventory)
		{
			SetOpen(false, false);
			return;
		}
		Fit();
		Build();
		Tick();
		Studio.Pump();
		// whoever turns a page at once does not wait for the cover
		if (turn < 1)
			opening = 1;
		if (opening < 1 && !staged)
			opening = Math.Min(1, opening + beat / Unfolding);
		// the clock of the turn begins when its pictures are ready
		if (ready2)
			turn = Math.Min(1, turn + beat * (queue != 0 ? 2.3f : 1) / Frames);
		if (turn >= 1 && queue != 0)
		{
			int d = Math.Sign(queue);
			queue -= d;
			Turn(d);
		}
		Ahead();
		K = Rest;
		O = home = new((int)((Main.screenWidth - W * K) / 2), (int)((Main.screenHeight - H * K) / 2));
		if (Play())
			return;
		bool whole = opening >= 1;

		Mouse = !PlayerInput.IgnoreMouseInterface && !RecipeLink.MouseOver() && opening > .9f;
		RecipeType = Main.GameUpdateCount % 10 == 0 ? RecipeLink.Showing() : RecipeType;
		click = Mouse && Main.mouseLeft && Main.mouseLeftRelease;
		rclick = Mouse && Main.mouseRight && Main.mouseRightRelease;
		Hover = 0;
		HoverText = null;
		lead = 0;
		leadChapter = -1;
		Search.Input();
		bool over = In(-60, -44, W + 60, H + 94) || OverMenu || OverBar || OverDrawer || In(908, -46, 58, 50);

		Img(Tex("Shadow"), -70, -40, W + 140, H + 110, Color.White * .55f);
		Away((1 - Slid(.60f, .36f)) * 110, 0, Drawer);
		Away((1 - Slid(.58f, .36f)) * -(Slim + 60), 0, Menu);
		Away(0, (1 - Slid(.64f, .32f)) * 74, () =>
		{
			ClassTabs();
			Cog();
			Closer();
		});
		Flush();
		Away(0, (1 - Slid(.66f, .32f)) * -110, () =>
		{
			Crisp(() => Img(Tex("Ribbon"), 486, 592, 28, 92, Color.White));
			Bar();
		});
		if (!whole)
		{
			Away(0, (1 - Slid(.62f, .32f)) * 74, Search.Draw);
			Main.LocalPlayer.mouseInterface = true;
		}
		Crisp(() => Img(Tex("Book"), 0, 0, W, H, Color.White));

		Leaves(1);
		Alpha = 1;
		Footer();

		if (over && Mouse)
		{
			Main.LocalPlayer.mouseInterface = true;
			PlayerInput.LockVanillaMouseScroll("FargoGuide/Book");
			int wheel = PlayerInput.ScrollWheelDeltaForUI;
			// the game paints several times between two updates, and the same notch is still there every time: it counts once
			PlayerInput.ScrollWheelDeltaForUI = 0;
			if (wheel != 0 && !BarWheel(wheel) && !MenuWheel(wheel) && !DrawerWheel(wheel))
				Roll(wheel);
		}
		bool next = Struck(Keys.Right), previous = Struck(Keys.Left), leave = Struck(Keys.Back);
		if (!Main.drawingPlayerChat && !Main.editSign && !Main.editChest && !Search.Active)
		{
			if (next) Turn(1);
			if (previous) Turn(-1);
		}

		if (Hover > 0)
		{
			var it = ContentSamples.ItemsByType[Hover].Clone();
			Main.HoverItem = it;
			Main.hoverItemName = it.Name;
			GuideTooltip.Type = Hover;
			GuideTooltip.Lines = new(HoverLines);
			GuideTooltip.Frame = Main.GameUpdateCount;
			if (click)
			{
				SoundEngine.PlaySound(SoundID.MenuTick);
				ShowCard(Hover);
			}
			else if (rclick && !RecipeLink.Show(Hover))
				ShowCard(Hover);
		}
		else
		{
			if (HoverText != null)
				Main.instance.MouseText(HoverText);
			if (lead != 0 && Clicked())
				ShowCard(lead);
			else if (leadChapter >= 0 && Clicked())
			{
				if (leadLesson >= 0)
					Jump(leadChapter, leadLesson);
				else
					Jump(leadChapter);
			}
			else if (over && (rclick || leave && !Main.drawingPlayerChat && !Search.Active))
				Back();
		}
		if (over && Mouse && (click || rclick))
		{
			Main.mouseLeftRelease = false;
			Main.mouseRightRelease = false;
		}
		if (whole)
			Search.Draw();
	}

	private static bool Flat(string texture, float x, float y, float w, float h, string tip, SpriteEffects fx = SpriteEffects.None)
	{
		bool on = In(x - 6, y - 6, w + 12, h + 12);
		Img(Tex(texture), x - (on ? 2 : 0), y - (on ? 2 : 0), w + (on ? 4 : 0), h + (on ? 4 : 0), Color.White * (on ? 1 : .88f), null, fx);
		if (on)
			HoverText = tip;
		return on && Clicked();
	}

	private static int lead, leadChapter, leadLesson;
	/// <summary>The thing under the mouse opens this page when it is clicked.</summary>
	internal static void Lead(int page, string text = null)
	{
		lead = page;
		HoverText = (text != null ? text + "\n" : "") + FargoGuide.T("OpenPage");
	}
	internal static void LeadTo(int chapter, string text, int lesson = -1)
	{
		bool open = Progress.Unlocked(chapter);
		if (open && (Card != 0 || chapter != Chapter || lesson >= 0))
			(leadChapter, leadLesson) = (chapter, lesson);
		HoverText = leadChapter == chapter ? text + "\n" + FargoGuide.T("OpenPage") : text;
	}

	private static string Title(int chapter, int card) => Lore.Is(card) ? Lore.Name(card) : card == Wild.Index ? FargoGuide.T("Creatures") : card >= Wild.Lands ? Wild.Name(card) : card < 0 ? Lang.GetNPCNameValue(-card) : card > 0 ? Lang.GetItemNameValue(card) : chapter < 0 ? FargoGuide.T("Contents") : GuideData.Chapters[chapter].Name;

	/// <summary>Colour of a chapter: the tab, the lettering, the arrows and the paint on its pages.</summary>
	internal static Color Tint(string k) => k.StartsWith("s_") ? Own(k) : Paints(k);

	private static readonly Dictionary<string, Color> own = new();
	/// <summary>A soul or a force has the colour of its own picture: the mean of its bright dots, made pale enough for paper.</summary>
	private static Color Own(string k)
	{
		if (own.TryGetValue(k, out var c))
			return c;
		int type = GuideData.Item(GuideData.Chapters.Find(q => q.k == k)?.item);
		if (type <= 0)
			return own[k] = Paints(k);
		Main.instance.LoadItem(type);
		var t = TextureAssets.Item[type].Value;
		var src = Main.itemAnimations[type]?.GetFrame(t) ?? t.Bounds;
		var px = new Color[src.Width * src.Height];
		t.GetData(0, src, px, 0, px.Length);
		Vector3 sum = default;
		float all = 0;
		foreach (var q in px)
		{
			// grey outlines say nothing about the colour
			float hi = Math.Max(q.R, Math.Max(q.G, q.B)), lo = Math.Min(q.R, Math.Min(q.G, q.B)), w = q.A > 100 && hi > 60 ? (hi - lo) * (hi - lo) + 40 : 0;
			sum += q.ToVector3() * w;
			all += w;
		}
		if (all <= 0)
			return own[k] = Paints(k);
		var hsl = Main.rgbToHsl(new Color(sum / all));
		return own[k] = Main.hslToRgb(hsl.X, Math.Clamp(hsl.Y, .25f, .62f), .70f);
	}

	private static Color Paints(string k) => k switch
	{
		"start" => new(134, 172, 84), "trojan" => new(190, 134, 78), "king" => new(82, 146, 224), "eye" => new(78, 194, 172), "coffin" => new(226, 180, 78),
		"eater" => new(148, 112, 196), "brain" => new(224, 104, 116), "bee" => new(240, 186, 52), "deer" => new(146, 190, 214), "skel" => new(178, 160, 206),
		"devi" => new(244, 134, 180), "wof" => new(208, 66, 62), "hm" => new(240, 160, 200), "qslime" => new(198, 142, 236), "baron" => new(84, 134, 178),
		"twins" => new(226, 78, 60), "destroyer" => new(112, 146, 186), "prime" => new(174, 124, 112), "life" => new(248, 212, 116), "plant" => new(236, 104, 158),
		"golem" => new(214, 134, 62), "betsy" => new(238, 106, 48), "empress" => new(252, 184, 208), "duke" => new(72, 182, 162), "cult" => new(74, 110, 206),
		"ml" => new(92, 204, 172), "champ" => new(232, 188, 64), "eri" => new(104, 88, 190), "abom" => new(242, 144, 50), "mutant" => new(68, 198, 206),
		"ev_blood" => new(204, 52, 64), "ev_slime" => new(110, 180, 236), "ev_goblin" => new(120, 172, 92), "ev_ooa" => new(206, 108, 200), "ev_legion" => new(196, 220, 234), "ev_pirate" => new(196, 146, 84),
		"ev_eclipse" => new(236, 150, 54), "ev_pumpkin" => new(238, 130, 44), "ev_frost" => new(126, 200, 236), "ev_martian" => new(134, 206, 116), "ev_lunar" => new(146, 124, 214),
		_ => new(222, 120, 150),
	};

	/// <summary>Head icon of the chapter. It stays black until the boss is defeated.</summary>
	public static void Icon(int c, float cx, float cy, float size)
	{
		if (c < 0)
		{
			Drawn(c == -3 ? "lore" : c == -2 ? "creatures" : "contents", cx, cy, size, Color.White);
			return;
		}
		var ch = GuideData.Chapters[c];
		Drawn(ch.k, cx, cy, size, Color.White);
	}

	private static void Drawn(string name, float cx, float cy, float size, Color c) => Symbol(name, cx, cy, size * .92f, c);

	public static Texture2D Head(int npc)
	{
		if (npc <= 0)
			return null;
		int i = NPCID.Sets.BossHeadTextures[npc];
		if (npc == NPCID.Spazmatism) i = 20;
		if (i < 0 && npc < NPCID.Count)
			i = npc switch { NPCID.SkeletronPrime => 18, NPCID.Retinazer => 15, NPCID.TheDestroyer => 25, NPCID.WallofFlesh => 22, NPCID.BrainofCthulhu => 23, NPCID.CultistBoss => 24, NPCID.MoonLordCore => 8, NPCID.EyeofCthulhu => 0, NPCID.EaterofWorldsHead => 2, NPCID.Plantera => 11, NPCID.Golem => 5, NPCID.DukeFishron => 4, NPCID.DD2Betsy => 34, NPCID.SkeletronHead => 19, NPCID.QueenBee => 14, NPCID.KingSlime => 7, NPCID.HallowBoss => 37, NPCID.QueenSlimeBoss => 38, NPCID.Deerclops => 39, _ => -1 };
		if (i >= 0 && i < TextureAssets.NpcHeadBoss.Length)
			return TextureAssets.NpcHeadBoss[i].Value;
		if (NPCLoader.GetNPC(npc) is { } m && ModContent.RequestIfExists<Texture2D>(m.BossHeadTexture, out var a, AssetRequestMode.ImmediateLoad))
			return a.Value;
		return null;
	}

	private static readonly float[] classY = new float[12];
	private static void ClassTabs()
	{
		if (Chapter < 0 || Chapter >= GuideData.Handbook)
			return;
		// the row ends beside the cross and grows to the left, up to the search
		const float w = 52, right = 896, left = 434;
		int n = Classes.Length;
		float step = Math.Min(60, (right - w - left) / (n - 1)), start = right - w - (n - 1) * step;
		for (int i = 0; i < n; i++)
		{
			float x = start + i * step;
			// on other pages none of them is the chosen one
			bool on = Classes[i] == Class && Card == 0, h = In(x, -52, w, 56);
			Glide(ref classY[i], on ? -56 : h ? -52 : -47, .25f);
			float y = classY[i];
			Crisp(() =>
			{
				Flap("TabUp", x, y, w, 68, Color.Lerp(on ? new Color(255, 196, 214) : new Color(222, 200, 180), Color.White, h ? .35f : 0), on);
			});
			// in the middle of what is seen above the book, so the room is the same above and below
			if (i == 0)
				Icon(Chapter, x + w / 2, y / 2 + 3.5f, on || h ? 36 : 34);
			else
				Emblem(Classes[i], x + w / 2, y / 2 + 3.5f, on || h ? 34 : 32);
			if (!h)
				continue;
			HoverText = i == 0 ? FargoGuide.T(GuideData.Chapters[Chapter] is { ev: 1 } ? "TabEvent" : GuideData.Chapters[Chapter].b.Any(b => !b.Mini) ? "TabBoss" : "TabStage", GuideData.Chapters[Chapter].Name) : Guilds.Title(Classes[i]) + (Guilds.Get(Classes[i]) is { } g ? "\n" + FargoGuide.T("GearMod", Info.Clean(g.Class.Mod.DisplayName)) : "");
			if (Clicked())
			{
				SoundEngine.PlaySound(SoundID.MenuTick);
				Choose(i);
			}
		}
	}

	private static void Button()
	{
		var cfg = GuideConfig.Instance;
		if (!Main.playerInventory || !cfg.ShowButton)
		{
			dragging = false;
			return;
		}
		K = 1;
		var b = ChecklistLink.Button() + new Vector2(-42 + cfg.ButtonX, cfg.ButtonY);
		var t = Tex("Button");
		O = new Vector2(Math.Clamp(Main.screenWidth + b.X, 0, Main.screenWidth - t.Width), Math.Clamp(Main.screenHeight + b.Y, 0, Main.screenHeight - t.Height));
		Mouse = !PlayerInput.IgnoreMouseInterface;
		bool h = In(-2, -2, t.Width + 4, t.Height + 4);
		bool news = Hints.Urgent;
		if (h || dragging || news)
			Img(Tex("ButtonGlow"), -2, -2, t.Width + 4, t.Height + 4, h || dragging ? Color.Goldenrod : Color.Lerp(new Color(255, 110, 160), Color.White, .5f + .5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4)));
		Img(t, 0, 0, t.Width, t.Height, Color.White * (h ? 1 : .86f));
		if (news)
			Crisp(() => Medal("Hint", t.Width - 4, 5, Color.White));
		if (h || dragging)
		{
			Main.LocalPlayer.mouseInterface = true;
			if (!dragging)
				Main.instance.MouseText(FargoGuide.T("Button"));
			if (Main.mouseLeft && Main.mouseLeftRelease)
			{
				Main.mouseLeftRelease = false;
				SetOpen(true);
			}
		}
		if (h && Main.mouseRight && Main.mouseRightRelease)
		{
			dragging = true;
			dragFrom = Main.MouseScreen - new Vector2(cfg.ButtonX, cfg.ButtonY);
		}
		if (!dragging)
			return;
		var d = Main.MouseScreen - dragFrom;
		cfg.ButtonX = (int)d.X;
		cfg.ButtonY = (int)d.Y;
		if (!Main.mouseRight)
		{
			dragging = false;
			cfg.SaveChanges(null, null, true, false);
		}
	}
}
