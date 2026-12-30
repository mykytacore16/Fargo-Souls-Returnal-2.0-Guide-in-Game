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
	public static readonly string[] Classes = { null, "melee", "ranged", "magic", "summon" };

	/// <summary>Where the reader came from by links, the last page on top.</summary>
	private static readonly Stack<(int chapter, int card, int spread)> trail = new();
	/// <summary>0: the chapter itself. Otherwise an item, a creature with a minus, or a place (see Wild).</summary>
	private static int Card;
	private static List<Page> pages = new();
	private static string built;
	private static float turn = 1, openAnim;
	private static int turnDir = 1;
	private static float[] tabX = Array.Empty<float>();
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
		if (!open)
			return;
		Main.playerInventory = false;
		ChecklistLink.Close();
		openAnim = 0;
		asked = 0;
		// the pages made in advance are still right if nobody was beaten since then
		beaten = GuideData.Chapters.Count(Progress.Done);
		Collected.Reset();
		if (Card == 0 && Chapter >= 0)
			GuidePlayer.Local.Mark("open:" + GuideData.Chapters[Chapter].k);
		if (fresh)
		{
			fresh = false;
			Chapter = CurrentChapter();
			Spread = 0;
		}
	}

	/// <summary>The first unfinished chapter after the last finished one.</summary>
	public static int CurrentChapter()
	{
		var l = GuideData.Chapters;
		int last = l.FindLastIndex(c => c.ev == 0 && c.k != "hm" && Progress.Done(c));
		return Math.Clamp(last + 1, 0, Progress.Top());
	}

	public static void Go(int chapter, int spread = 0, int dir = 0)
	{
		if (chapter >= 0 && !Progress.Unlocked(chapter))
			return;
		int far = Math.Abs(chapter - Chapter);
		Flip(dir != 0 ? dir : chapter >= Chapter ? 1 : -1, dir != 0 ? 1 : 2 + far / 6);
		Chapter = chapter;
		trail.Clear();
		Card = 0;
		built = null;
		Build();
		Spread = spread < 0 ? Spreads - 1 : spread;
	}

	/// <summary>Opens a chapter by a link: the way back is remembered.</summary>
	public static void Jump(int chapter)
	{
		if (chapter >= 0 && !Progress.Unlocked(chapter) || Card == 0 && chapter == Chapter)
			return;
		trail.Push((Chapter, Card, Spread));
		Flip(chapter >= Chapter && Card == 0 ? 1 : -1, 6);
		Chapter = chapter;
		Card = 0;
		Spread = 0;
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
		trail.Push((Chapter, Card, Spread));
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
		var (chapter, card, spread) = trail.Pop();
		Flip(-1, far ? 6 : 3);
		(Chapter, Card) = (chapter, card);
		built = null;
		Build();
		Spread = Math.Clamp(spread, 0, Spreads - 1);
	}

	public static int Spreads => Math.Max(1, (pages.Count + 1) / 2);

	public static void Turn(int d)
	{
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
		else if (d > 0 && Neighbour(1) is var n and >= 0)
			Go(n, 0, 1);
		else if (d < 0 && Chapter >= 0)
			Go(Neighbour(-1), -1, -1);
	}

	/// <summary>Next or previous open chapter in the order of the menu, -1 if there is none.</summary>
	private static int Neighbour(int d)
	{
		var l = Chapter >= GuideData.Handbook && Chapter < GuideData.Souls ? Enumerable.Range(GuideData.Handbook, GuideData.Souls - GuideData.Handbook).ToList()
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
		string key = $"{beaten}|{Chapter}|{Card}|{Class}|{Progress.Top()}|{GuideConfig.Instance.ShowAllChapters}{GuideConfig.Instance.ShowTricks}|{Terraria.Localization.Language.ActiveCulture.Name}|{Progress.Eternity}|{Main.GameMode}|{Rest:0.000}|{Main.UIScale:0.000}|{(Chapter >= 0 ? GuideData.Chapters[Chapter].b.Count(Progress.Down) : 0)}";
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
		string[] own = { "Pixel", "Book", "Shadow", "Tab", "Panel", "Ribbon", "Cross", "Check", "Hammer", "Tape", "Note", "Card", "Leaf0", "Leaf1", "Leaf2", "Leaf3", "Leaf4", "Leaf5", "Blot0", "Blot1", "Blot2", "Cup", "Drops" };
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
		return owned.GetValueOrDefault(type);
	}

	public static bool CanCraft(int type)
	{
		foreach (var r in GuideData.Recipes(type))
			if (r.requiredItem.All(q => GuideData.Variants(r, q.type).Sum(Owned) >= q.stack))
				return true;
		return false;
	}

	private static void Point(int type, string note, int variants)
	{
		Hover = type;
		HoverLines.Clear();
		if (variants > 1)
			HoverLines.Add(FargoGuide.T("AnyOf", variants));
		if (note != null)
			HoverLines.Add(note);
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
		openAnim = Math.Min(1, openAnim + .09f * beat);
		// a brisk hand: one leaf takes a fifth of a second, a whole stack half a second
		turn = Math.Min(1, turn + beat * 1.8f / Frames);
		Ahead();
		K = Rest * (.94f + .06f * MathF.Sin(openAnim * MathHelper.PiOver2));
		O = new Vector2(Main.screenWidth - W * K, Main.screenHeight - H * K) / 2 + new Vector2(0, (1 - openAnim) * 26);
		O = new((int)O.X, (int)O.Y);
		float a0 = openAnim;

		Mouse = !PlayerInput.IgnoreMouseInterface && !RecipeLink.MouseOver();
		RecipeType = Main.GameUpdateCount % 10 == 0 ? RecipeLink.Showing() : RecipeType;
		click = Mouse && Main.mouseLeft && Main.mouseLeftRelease;
		rclick = Mouse && Main.mouseRight && Main.mouseRightRelease;
		Hover = 0;
		HoverText = null;
		lead = 0;
		leadChapter = -1;
		Search.Input();
		bool over = In(-60, -44, W + 60, H + 94) || In(W - 4, MenuTop, MenuWidth + 26, MenuBottom - MenuTop);

		Alpha = a0;
		Img(Tex("Shadow"), -70, -40, W + 140, H + 110, Color.White * .55f);
		Tabs();
		ClassTabs();
		Img(Tex("Ribbon"), 486, 596, 28, 78, Color.White);
		Img(Tex("Book"), 0, 0, W, H, Color.White);

		Leaves(a0);
		Alpha = a0;
		Footer();

		if (over && Mouse)
		{
			Main.LocalPlayer.mouseInterface = true;
			PlayerInput.LockVanillaMouseScroll("FargoGuide/Book");
			int wheel = PlayerInput.ScrollWheelDeltaForUI;
			if (wheel != 0 && !MenuWheel(wheel))
				Turn(wheel < 0 ? 1 : -1);
		}
		if (!Main.drawingPlayerChat && !Main.editSign && !Main.editChest && !Search.Active)
		{
			if (Main.keyState.IsKeyDown(Keys.Right) && Main.oldKeyState.IsKeyUp(Keys.Right)) Turn(1);
			if (Main.keyState.IsKeyDown(Keys.Left) && Main.oldKeyState.IsKeyUp(Keys.Left)) Turn(-1);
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
			else if (over && (rclick || Main.keyState.IsKeyDown(Keys.Back) && Main.oldKeyState.IsKeyUp(Keys.Back) && !Main.drawingPlayerChat && !Search.Active))
				Back();
		}
		if (over && Mouse && (click || rclick))
		{
			Main.mouseLeftRelease = false;
			Main.mouseRightRelease = false;
		}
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

	private static void Footer()
	{
		bool next = Spread + 1 < Spreads || (Card == 0 && Neighbour(1) >= 0);
		if (Spread > 0 || Chapter >= 0 || Card != 0)
			if (Turner(false, FargoGuide.T(Card != 0 && Spread == 0 ? "Back" : "Prev")))
				Turn(-1);
		if (next && Turner(true, FargoGuide.T("Next")))
			Turn(1);
		if (Flat("Cross", 944, 22, 20, 20, FargoGuide.T("Close")))
			SetOpen(false);
		if (trail.Count > 0)
		{
			// the way back is always in sight
			var (c, k, _) = trail.Peek();
			string way = FargoGuide.T("BackTo", Title(c, k));
			float z = Math.Min(.86f, .86f * 380 / Math.Max(1, Width(way, .86f))), w = Width(way, z);
			bool on = In(78, 530, w + 8, 28);
			Text(way, 82, 535, z, on ? Red : Accent);
			Under(82, 554, w, on ? Red : Accent * .7f, on ? 2 : 1.3f, 5);
			if (on)
			{
				HoverText = FargoGuide.T("Back");
				if (Clicked())
					Back();
			}
		}
		string s = Title(Chapter, Card);
		s += Spreads > 1 ? $"  ·  {Spread + 1} / {Spreads}" : "";
		Text(s, 738 - Width(s, .86f) / 2, 535, .86f, Faded);
	}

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

	private const float TH = 46, TW = 70;

	/// <summary>
	/// Bosses are in the unfolding lists at the right edge, the contents and the handbook at the left one.
	/// </summary>
	private static void Tabs()
	{
		var l = GuideData.Chapters;
		if (tabX.Length != l.Count + 1)
			tabX = new float[l.Count + 1];
		Creatures();
		World();
		TabAt(-1, 0, 30, In(-TW, 30, TW, TH), Card == 0 && Chapter < 0, 1);
		for (int i = GuideData.Handbook; i < GuideData.Souls; i++)
		{
			if (!Progress.Unlocked(i))
				continue;
			float at = TabTop(i - GuideData.Handbook);
			TabAt(i, 0, at, In(-TW, at, TW, TH * TabSize), Card == 0 && Chapter == i, TabSize);
		}
		Menu();
	}

	private static float beastX;
	/// <summary>Tab of the encyclopedia of creatures, the last one at the left side.</summary>
	private static void Creatures()
	{
		float at = TabTop(GuideData.Souls - GuideData.Handbook - (Tricks ? 0 : 1));
		bool cur = Card < 0 || Card >= Wild.Lands && !Lore.Is(Card), hover = In(-TW, at, TW, TH * TabSize);
		Glide(ref beastX, cur ? 22 : hover ? 13 : 0, .28f);
		Tab(-2, 0, at, beastX, hover, cur, TabSize);
		if (!hover)
			return;
		HoverText = FargoGuide.T("Creatures");
		if (Clicked())
			ShowCard(Wild.Index);
	}

	private static float loreX;
	/// <summary>Tab of the articles about how the world works, under the creatures.</summary>
	private static void World()
	{
		float at = TabTop(GuideData.Souls - GuideData.Handbook + (Tricks ? 1 : 0));
		bool cur = Lore.Is(Card), hover = In(-TW, at, TW, TH * TabSize);
		Glide(ref loreX, cur ? 22 : hover ? 13 : 0, .28f);
		Tab(-3, 0, at, loreX, hover, cur, TabSize);
		if (!hover)
			return;
		HoverText = FargoGuide.T("Lore");
		if (Clicked())
			ShowCard(Lore.Index);
	}

	private static bool Tricks => GuideConfig.Instance.ShowTricks || GuideConfig.Instance.ShowAllChapters;
	/// <summary>Height of a tab at the left side: they stand closer when there is one more of them.</summary>
	private static float TabTop(int i) => 88 + i * TabStep;
	private static float TabStep => Math.Min(54, 424f / Math.Max(1, GuideData.Souls - GuideData.Handbook + (Tricks ? 1 : 0)));
	/// <summary>Many tabs are smaller, so that none covers the next one.</summary>
	private static float TabSize => Math.Min(1, (TabStep - 2) / TH);

	/// <param name="side">0 left, 1 right, 2 bottom.</param>
	private static void TabAt(int c, int side, float at, bool hover, bool cur, float size)
	{
		ref float tx = ref tabX[c + 1];
		Glide(ref tx, cur ? 22 : hover ? 13 : 0, .28f);
		Tab(c, side, at, tx, hover, cur, size);
		if (!hover)
			return;
		HoverText = c < 0 ? FargoGuide.T("Contents") : GuideData.Chapters[c].Name + (Progress.Done(GuideData.Chapters[c]) ? "" : "\n" + FargoGuide.T(c >= GuideData.Bosses ? "NotBeatenEvent" : "NotBeaten"));
		if (Clicked())
			Go(c);
	}

	private static void Tab(int c, int side, float at, float slide, bool hover, bool cur, float size)
	{
		var col = c == -3 ? new Color(140, 176, 214) : c == -2 ? new Color(150, 190, 120) : c < 0 ? new Color(238, 224, 196) : Tint(GuideData.Chapters[c].k);
		if (!hover && !cur)
			col = Color.Lerp(col, new Color(90, 60, 60), .14f);
		var t = Tex("Tab");
		float w = TW * (side == 2 ? 1 : size), h = TH * size;
		// centre of the tab and the direction it sticks out
		float cx = side == 2 ? at + h / 2 : side == 0 ? 24 - w / 2 - slide : W - 24 + w / 2 + slide, cy = side == 2 ? H - 28 + w / 2 + slide * .7f : at + h / 2;
		float rot = side == 2 ? MathHelper.PiOver2 : side == 0 ? MathHelper.Pi : 0;
		void One(float dx, float dy, float grow, Color k) => Sb.Draw(t, P(cx + dx, cy + dy), null, k * Alpha, rot, t.Size() / 2, new Vector2((w + grow) * K / t.Width, (h + grow) * K / t.Height), side == 0 ? SpriteEffects.FlipVertically : SpriteEffects.None, 0);
		One(2, 3, 0, Color.Black * .28f);
		if (cur)
			One(0, 0, 8, new Color(255, 244, 214));
		One(0, 0, 0, col);
		if (c >= 0 && !GuidePlayer.Local.Seen("open:" + GuideData.Chapters[c].k))
			One(0, 0, 0, Color.White * (.30f + .25f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5)));
		float o = side == 0 ? -8 : 8;
		Icon(c, side == 2 ? cx : cx + o, side == 2 ? cy + 8 : cy, (cur || hover ? 43 : 38) * (side == 2 ? size * .98f : size));
	}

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

	private static readonly float[] classY = new float[5];
	private static void ClassTabs()
	{
		if ((Chapter < 0 || Chapter >= GuideData.Handbook) && Card == 0)
			return;
		for (int i = 0; i < 5; i++)
		{
			float x = 556 + i * 60, w = 52;
			bool on = Classes[i] == Class, h = In(x, -42, w, 48);
			Glide(ref classY[i], on ? -46 : h ? -42 : -36, .25f);
			float y = classY[i];
			var c = Color.Lerp(on ? new Color(255, 196, 214) : new Color(214, 190, 170), Color.White, h ? .35f : 0);
			var t = Tex("Tab");
			Sb.Draw(t, P(x + w / 2, y + 34), null, c * Alpha, -MathHelper.PiOver2, t.Size() / 2, new Vector2(68 * K / t.Width, w * K / t.Height), SpriteEffects.None, 0);
			Drawn(Classes[i] ?? "all", x + w / 2, y + 24, on || h ? 42 : 37, Color.White);
			if (!h)
				continue;
			HoverText = FargoGuide.T("Class" + (Classes[i] ?? "all"));
			if (Clicked())
			{
				Class = Classes[i];
				built = null;
				SoundEngine.PlaySound(SoundID.MenuTick);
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
		bool news = false;
		for (int i = 0; i < GuideData.Chapters.Count; i++)
			news |= Progress.Unlocked(i) && !GuidePlayer.Local.Seen("open:" + GuideData.Chapters[i].k);
		if (h || dragging || news)
			Img(Tex("ButtonGlow"), -2, -2, t.Width + 4, t.Height + 4, h || dragging ? Color.Goldenrod : Color.Lerp(new Color(255, 110, 160), Color.White, .5f + .5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4)));
		Img(t, 0, 0, t.Width, t.Height, Color.White * (h ? 1 : .86f));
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
