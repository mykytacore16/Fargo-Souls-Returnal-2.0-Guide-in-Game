using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

internal class Page
{
	public const float Width = 436, Height = 484, Top = 44;
	/// <summary>Width of one of the two columns.</summary>
	public const float Half = 210, Gap = 16;
	public readonly List<(Block b, float x, float y)> Blocks = new();
	public readonly Sheet Sheet = new();
	public void Draw(float x)
	{
		foreach (var (b, bx, y) in Blocks)
		{
			Book.Th = b.Tilt;
			Book.Pivot = new Vector2(x + bx + b.W / 2, Top + y + b.H / 2);
			b.Draw(x + bx, Top + y);
		}
		Book.Th = 0;
	}
}

internal abstract class Block
{
	public float H, W = Page.Width, Tilt;
	/// <summary>Number of the lesson of the handbook this block tells, so that a link can lead to it.</summary>
	public int LessonNo = -1;
	public abstract void Draw(float x, float y);

	/// <summary>The page will be opened soon: everything that takes time is begun now.</summary>
	public virtual void Soon()
	{
		foreach (int i in Things)
			Measure.Fetch(i);
	}

	/// <summary>What this block is about: items as they are, creatures with a minus. A drawing of the real thing may stand next to it.</summary>
	public virtual IEnumerable<int> Things => Array.Empty<int>();
	/// <summary>Where exactly this thing stands inside the block, null when an arrow cannot show it.</summary>
	public virtual Vector2? Seat(int id) => Things.Where(t => t != 0).Distinct().Take(2).ToList() is { Count: 1 } one && one[0] == id ? new Vector2(Math.Min(W, 60) / 2, 24) : null;
	/// <summary>Kinds of drawings that suit this block: armor, weapons of a class, potions, boots.</summary>
	public virtual IEnumerable<string> Topics => Things.Where(t => t > 0).Select(Kinds.Of).Where(k => k != null);

	/// <summary>Takes its place on the page. A block with free places inside marks only what is really covered, drawings may stand in the rest.</summary>
	public virtual void Occupy(Sheet s, float x, float y) => s.Mark(x - 3, y - 1, W + 6, H + 7);
	/// <summary>Has free places inside.</summary>
	public virtual bool Open => false;

	/// <summary>Small steady angle: nothing on a sketchbook page is perfectly straight.</summary>
	protected static float Lean(int seed, float max) => max * MathF.Sin(seed * 12.9898f + 1.3f);

	/// <summary>Wrapped text. It is never cut: the block grows with it.</summary>
	protected static List<string> Fit(string text, float w, float scale) => string.IsNullOrWhiteSpace(text) ? new() : Book.Wrap(text, w, scale);

	/// <summary>Whole text in the given number of lines: when it does not fit, the letters get smaller, nothing is cut off.</summary>
	protected static List<string> Fit(string text, float w, ref float scale, int lines)
	{
		var l = Fit(text, w, scale);
		while (scale > .52f && (l.Count > lines || l.Max(q => Book.Width(q, 1)) * scale > w + 2))
			l = Fit(text, w, scale -= .02f);
		return l;
	}

	protected static void Text(List<string> l, float x, float y, float scale, float lead, Color c, bool right = false, float w = 0)
	{
		for (int i = 0; i < l.Count; i++)
			Book.Text(l[i], x + (right ? w - Book.Width(l[i], scale) : 0), y + i * lead, scale, c);
	}
}

internal class TextBlock : Block
{
	private readonly List<string> lines;
	private readonly float scale, lead;
	private readonly Color color;
	private readonly bool center;
	public TextBlock(string text, float scale, Color color, float w = Page.Width, bool center = false, float after = 6)
	{
		this.scale = scale;
		this.color = color;
		this.center = center;
		W = w;
		lead = 23.5f * scale;
		lines = Book.Wrap(text, w, scale);
		H = lines.Count * lead + after;
	}
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < lines.Count; i++)
			Book.Text(lines[i], x + (center ? (W - Book.Width(lines[i], scale)) / 2 : 0), y + i * lead, scale, color);
	}
}

/// <summary>Lettering: underlined, boxed, bracketed or with a star, always crooked.</summary>
internal class Heading : Block
{
	private readonly string text;
	private readonly float s;
	private readonly bool title;
	/// <summary>The words as they were given, and whether it is only a side note.</summary>
	public readonly string Said;
	public readonly bool Small;
	private readonly int kind, seed;
	public Heading(string text, float scale, int seed, float max = 420)
	{
		// a side note is written in plain letters, only sections and names are in capitals
		Said = text;
		Small = scale < .39f;
		this.text = scale < .39f ? text : text.ToUpper();
		this.seed = seed;
		title = scale > .6f;
		kind = title ? 0 : (seed * 7 + text.Length) % 8;
		s = Math.Min(scale, scale * (max - 34) / Math.Max(1, Book.Width(this.text, scale, true)));
		W = Book.Width(this.text, s, true) + 34;
		H = 52 * s + 12;
		Tilt = Lean(seed, title ? .035f : .05f);
	}
	public override void Draw(float x, float y)
	{
		float tw = W - 34, ox = x + 17, h = 50 * s;
		var c = Color.Lerp(Book.Accent, Book.Ink, title ? .75f : .45f);
		if (title || kind is 1 or 5)
			Book.Blot(ox - 26, y - 14, tw + 52, h + 30, seed, title ? .34f : .22f);
		// now and then the pen goes over the word twice
		if (title || kind == 6)
			Book.Text(text, ox + .9f, y + .5f, s, c * .5f, true);
		Book.Text(text, ox, y, s, c, true);
		if (kind is 0 or 3 or 7)
			Book.Under(ox, y + h + 2, tw, c, title ? 3 : 2.2f, seed);
		if (kind == 1)
			Book.Frame(ox - 10, y - 3, tw + 20, h + 5, c, 1.9f, seed);
		if (kind == 2)
			foreach (float q in new[] { ox - 13, ox + tw + 5 })
				Book.Line(new[] { new Vector2(q + (q < ox ? 8 : 0), y), new Vector2(q + (q < ox ? 0 : 8), y + h * .5f), new Vector2(q + (q < ox ? 8 : 0), y + h) }, c, 2.2f, seed);
		if (kind is 3 or 4)
			for (int i = 0; i < 3; i++)
			{
				var d = new Vector2(MathF.Cos(i * 1.05f + .3f), MathF.Sin(i * 1.05f + .3f)) * 6.5f;
				Book.Line(new[] { new Vector2(ox - 11, y + h * .48f) - d, new Vector2(ox - 11, y + h * .48f) + d }, c, 1.9f, seed + i);
			}
		if (kind == 4)
			for (int i = 0; i < 2; i++)
				Book.Line(new[] { new Vector2(ox - 2 + i * 9, y + h + 1 + i * 4), new Vector2(ox + tw * (.96f - i * .25f), y + h + i * 5 - 1) }, c, 1.9f, seed + i);
	}
}

/// <summary>A title together with what it announces: they never part, so it is always clear what belongs to what.</summary>
internal class Titled : Block
{
	private readonly List<(Block b, float x, float y)> parts = new();
	public Titled(Heading h, Block b, int seed)
	{
		W = Math.Max(b.W, h.W);
		float lead = seed % 3 == 0 ? (W - h.W) / 2 : seed % 3 == 1 ? 0 : Math.Min(14, W - h.W);
		parts.Add((h, lead, 0));
		parts.Add((b, b.W < W ? Math.Min(W - b.W, 6 + seed % 9) : 0, h.H + 3));
		H = h.H + 3 + b.H;
		LessonNo = b.LessonNo;
		Section = h.Small ? null : h.Said;
	}
	/// <summary>Name of the section that begins here.</summary>
	public readonly string Section;
	/// <summary>A large group of creatures stands under this title, it fills two facing pages.</summary>
	public bool Herds => parts[1].b is Herd;
	public override bool Open => parts[1].b.Open;
	/// <summary>Where the announced thing begins, and whether it begins with words and not with a picture.</summary>
	public float Lead => parts[1].y;
	public bool Wordy => parts[1].b is Faces or Tastes;
	public override void Occupy(Sheet s, float x, float y)
	{
		if (!Open)
		{
			base.Occupy(s, x, y);
			return;
		}
		foreach (var (b, dx, dy) in parts)
			b.Occupy(s, x + dx, y + dy);
	}
	public override IEnumerable<int> Things => parts.SelectMany(p => p.b.Things);
	public override Vector2? Seat(int id) => parts[1].b.Seat(id) is { } s ? s + new Vector2(parts[1].x, parts[1].y) : null;
	public override IEnumerable<string> Topics => parts.SelectMany(p => p.b.Topics);
	public override void Draw(float x, float y)
	{
		foreach (var (b, dx, dy) in parts)
		{
			Book.Th = b.Tilt;
			Book.Pivot = new Vector2(x + dx + b.W / 2, y + dy + b.H / 2);
			b.Draw(x + dx, y + dy);
		}
	}
}

/// <summary>Blocks that belong together, in one or two columns, each column is filled from the top.</summary>
internal class Grid : Block
{
	private readonly List<(Block b, float x, float y)> l = new();
	public Grid(IEnumerable<Func<float, Block>> make, float w)
	{
		int n = w > 330 ? 2 : 1;
		float cw = (w - (n - 1) * 14) / n;
		var y = new float[n];
		foreach (var m in make)
		{
			var b = m(cw);
			int c = Array.IndexOf(y, y.Min());
			l.Add((b, c * (cw + 14), y[c]));
			y[c] += b.H + 7;
		}
		W = w;
		H = Math.Max(10, y.Max() - 7);
	}
	public override IEnumerable<int> Things => l.SelectMany(b => b.b.Things);
	public override Vector2? Seat(int id)
	{
		foreach (var (b, dx, dy) in l)
			if (b.Seat(id) is { } s)
				return s + new Vector2(dx, dy);
		return null;
	}
	public override IEnumerable<string> Topics => l.SelectMany(b => b.b.Topics);
	public override void Draw(float x, float y)
	{
		foreach (var (b, dx, dy) in l)
		{
			Book.Th = b.Tilt;
			Book.Pivot = new Vector2(x + dx + b.W / 2, y + dy + b.H / 2);
			b.Draw(x + dx, y + dy);
		}
	}
}

/// <summary>Several small blocks one under another.</summary>
internal class Pile : Block
{
	private readonly List<Block> l;
	private readonly float gap;
	public Pile(IEnumerable<Block> l, float gap = 5)
	{
		this.l = l.ToList();
		this.gap = gap;
		W = this.l.Max(b => b.W);
		H = this.l.Sum(b => b.H + gap) - gap;
	}
	public override IEnumerable<int> Things => l.SelectMany(b => b.Things);
	public override Vector2? Seat(int id)
	{
		float y = 0;
		foreach (var b in l)
		{
			if (b.Seat(id) is { } s)
				return s + new Vector2(0, y);
			y += b.H + gap;
		}
		return null;
	}
	public override IEnumerable<string> Topics => l.SelectMany(b => b.Topics);
	public override void Draw(float x, float y)
	{
		foreach (var b in l)
		{
			Book.Th = b.Tilt;
			Book.Pivot = new Vector2(x + b.W / 2, y + b.H / 2);
			b.Draw(x, y);
			y += b.H + gap;
		}
	}
}

/// <summary>Scrap of paper taped to the page.</summary>
internal class Note : Block
{
	private readonly List<string> lines;
	private readonly bool card;
	private const float S = .90f, Lead = 21;
	public Note(string text, float w = Page.Width)
	{
		W = w;
		lines = Book.Wrap(text, w - 40, S);
		H = lines.Count * Lead + 48;
		Tilt = Lean(text.Length, .045f);
		card = text.Length % 2 == 0;
	}
	public override void Draw(float x, float y)
	{
		Book.Img(Book.Tex("Pixel"), x + 6, y + 15, W - 6, H - 20, new Color(70, 40, 30) * .14f);
		Book.Img(Book.Tex(card ? "Card" : "Note"), x, y + 8, W, H - 14, Color.White);
		Book.Img(Book.Tex("Tape"), x + W / 2 - 36, y - 3, 72, 23, Color.Lerp(Color.White, Book.Paint, .5f));
		Text(lines, x + 20, y + 25, S, Lead, card ? new Color(52, 30, 22) : Book.Teal);
	}
}

/// <summary>What an item does, in one or two sentences.</summary>
internal static class Info
{
	private static readonly Dictionary<int, string> memo = new();
	private static string culture;

	public static string Clean(string s)
	{
		for (int i = 0; i < 3; i++)
			s = Regex.Replace(s, @"\[c/[0-9A-Fa-f]+:((?:[^\[\]]|\[[^\]]*\])*)\]", "$1");
		// the sign stays with its number at the end of a line
		s = Regex.Replace(s, @"(\d)\s+%", "$1%");
		// the game puts the name of the mouse button into the sentence as it is
		if (s.Contains("Щелчок"))
			s = Regex.Replace(s, @"(?<=\b(?:[Нн]аж\w+|[Уу]держивайте) (?:Щелчок левой клавиши мыши и )?)Щелчок (прав|лев)ой клавиши мыши", "$1ую кнопку мыши").Replace("с помощью Щелчок правой клавиши мыши", "правой кнопкой мыши");
		return Dots(Regex.Replace(s, @"\[([a-zA-Z]+)(?:/[^:\]]*)?:([^\]]*)\](\s*)", Tag)).Trim();
	}

	/// <summary>
	/// Pictures inside of a sentence are left out. Mods have tags of their own, for example for names of buffs: the mod itself says what stands there,
	/// without that the sentence would lose its words.
	/// </summary>
	private static string Tag(Match m)
	{
		if (m.Groups[1].Value.ToLowerInvariant() is "i" or "item" or "g" or "glyph" or "a" or "achievement" or "n" or "name")
			return "";
		string body = m.Groups[2].Value.Trim(), said = "";
		try
		{
			said = string.Concat(Terraria.UI.Chat.ChatManager.ParseMessage(m.Value.Trim(), Color.White).Select(q => q.Text)).Trim();
		}
		catch { }
		if (said.Length == 0 || said[0] == '[' || said == body)
			said = ModContent.TryFind(body, out ModBuff b) ? b.DisplayName.Value : BuffID.Search.TryGetId(body[(body.LastIndexOf('/') + 1)..], out int id) ? Lang.GetBuffName(id) : body.Contains('/') ? "" : body;
		return said.Length == 0 ? "" : said + m.Groups[3].Value;
	}

	/// <summary>No trailing dots in the book: the thought either goes on or ends.</summary>
	public static string Dots(string s)
	{
		s = Regex.Replace(s, @"([!?])\s*(\.{2,}|…)", "$1");
		s = Regex.Replace(s, @"\s*(\.{2,}|…)\s*(?=\p{Ll})", ", ");
		return Regex.Replace(s, @"\s*(\.{2,}|…)", ".");
	}

	private static Dictionary<string, string[]> brief;
	/// <summary>Short descriptions written by hand: what the thing is good for, in one line.</summary>
	public static void Load(Mod mod) => brief = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string[]>>(mod.GetFileBytes("Assets/short.json"));

	private static string Brief(int type) => brief != null && brief.TryGetValue(type < ItemID.Count ? "Terraria/" + type : ItemLoader.GetItem(type).FullName, out var b) ? b[FargoGuide.Russian ? 0 : 1] : null;

	public static List<string> Tooltip(int type)
	{
		var tip = Lang.GetTooltip(type);
		return Enumerable.Range(0, tip.Lines).Select(tip.GetLine).Where(q => q != null && !q.Contains('{') && !q.Contains('<')).Select(Clean).Where(q => q.Length > 2).ToList();
	}

	public static string Effect(int type)
	{
		if (culture != Language.ActiveCulture.Name)
		{
			culture = Language.ActiveCulture.Name;
			memo.Clear();
		}
		if (memo.TryGetValue(type, out var s))
			return s;
		s = Brief(type) ?? "";
		if (s.Length == 0)
		foreach (string l in Tooltip(type))
		{
			// quotes are jokes, not explanations
			if (l[0] is '\'' or '"' or '«' or '“' or '(' || l.EndsWith(':'))
				continue;
			if (s.Length > 0 && s.Length + l.Length > 120)
				break;
			s += (s.Length == 0 ? "" : s[^1] is '.' or '!' or '?' ? " " : ". ") + l;
		}
		var i = ContentSamples.ItemsByType[type];
		// some short texts name the defense themselves
		if (i.defense > 0 && s.Length < 90 && !System.Text.RegularExpressions.Regex.IsMatch(s, $@"\b{i.defense} (к )?(защит|defense)"))
			s = FargoGuide.T("Defense", i.defense) + (s.Length > 0 ? ". " + s : "");
		return memo[type] = s;
	}

	/// <summary>Damage and the kind of a weapon in a few words: blade that hits only up close, boomerang, yoyo, bow. Empty for everything else.</summary>
	public static string Kind(int type)
	{
		string k = KindOf(type);
		if (k == null)
			return "";
		var i = ContentSamples.ItemsByType[type];
		string s = FargoGuide.T("Damage", i.damage) + ", " + (Guilds.Of(type) is { } guild ? Guilds.Title(guild).ToLower() : FargoGuide.T("Kind_" + k));
		if (i.mana > 0)
			s += ", " + FargoGuide.T("Mana", i.mana);
		return s;
	}

	/// <summary>Kind of a weapon in one word of the code. Null for everything else.</summary>
	public static string KindOf(int type)
	{
		var i = ContentSamples.ItemsByType[type];
		if (i.damage <= 0 || i.accessory || i.ammo > 0 && i.useStyle == 0)
			return null;
		var p = i.shoot > 0 && ContentSamples.ProjectilesByType.TryGetValue(i.shoot, out var q) ? q : null;
		string k;
		if (i.CountsAsClass(DamageClass.SummonMeleeSpeed) || p != null && ProjectileID.Sets.IsAWhip[i.shoot])
			k = "whip";
		else if (i.CountsAsClass(DamageClass.Summon))
			k = i.sentry ? "sentry" : "minion";
		else if (i.CountsAsClass(DamageClass.Magic))
			k = "magic";
		else if (i.CountsAsClass(DamageClass.Ranged))
			k = i.useAmmo == AmmoID.Arrow ? "bow" : i.useAmmo == AmmoID.Bullet ? "gun" : i.useAmmo == AmmoID.Dart ? "dart" : i.useAmmo == AmmoID.Gel ? "gel" : i.useAmmo == AmmoID.Rocket ? "rocket" : i.consumable ? "throw" : i.useAmmo > 0 ? "ammo" : "ranged";
		else if (ItemID.Search.TryGetName(type, out string called) && called is "FargowiltasSouls/Twinrangs" or "FargowiltasSouls/TwinRangs")
			k = "boomerang";
		else if (i.CountsAsClass(DamageClass.Melee))
			k = ItemID.Sets.Yoyo[type] || p?.aiStyle == ProjAIStyleID.Yoyo ? "yoyo" : ItemID.Sets.Spears[type] || p?.aiStyle == ProjAIStyleID.Spear ? "spear" : p?.aiStyle == ProjAIStyleID.Boomerang ? "boomerang" : p?.aiStyle == ProjAIStyleID.Flail ? "flail" : p == null || i.shoot <= 0 || i.noMelee && p.ownerHitCheck && p.aiStyle != 191 ? "blade" : i.noMelee ? "far" : "beam";
		else
			k = "any";
		return k;
	}

	/// <summary>Ingredients of the first recipe in words.</summary>
	public static string Parts(int type)
	{
		var r = Pages.Here(type);
		// two parts may have one name in the Russian game
		string all = string.Join(", ", r.requiredItem.Take(4).Select(q => (GuideData.Variants(r, q.type).Skip(1).Any() && r.ProcessGroupsForText(q.type, out string g) ? GuideData.Group(g, GuideData.Variants(r, q.type)) : Lang.GetItemNameValue(q.type)) + (q.stack > 1 ? " ×" + q.stack : "")).Distinct());
		return r.requiredItem.Count > 4 ? FargoGuide.T("PartsMore", all, r.requiredItem.Count - 4) : all;
	}

	/// <summary>The word "Drops" is clear without saying it.</summary>
	public static string Short(string s)
	{
		if (s == null)
			return "";
		foreach (string p in new[] { "Падает: ", "Dropped by: ", "Откройте: ", "Open: " })
			if (s.StartsWith(p))
				s = s[p.Length..];
		return s;
	}
}

/// <summary>A note about one item. Size, side, lettering and width differ every time, as if there was as much space left as there was.</summary>
internal class ItemNote : Block
{
	private readonly int type, mob, seed, look;
	private readonly bool right, eternity, wide, beside;
	private readonly List<string> name, effect, kind, way = new();
	private readonly string rate;
	private readonly List<(int[] t, int n, string note)> ing = new();
	private readonly float lie, down, mark, box, nameS, rowY, huntY, nameX, nameW, effX, effY, effW, es, el, isize, nl;
	/// <summary>Who has to be hunted and for which part exactly.</summary>
	private readonly List<(int npc, int part, float rate, List<string> name)> hunt = new();
	private const float HW = 132, HS = .74f;
	private const float WS = .80f, WL = 18.6f;
	/// <summary>Middle of the item, for arrows.</summary>
	public Vector2 Center => new(right ? W - lie / 2 : lie / 2, box / 2);
	/// <summary>Short remark of the author at the edge of the note.</summary>
	private readonly string remark;

	public ItemNote(int type, float w, int seed, bool big = false, Drop drop = null, bool ev = false)
	{
		var r = new Random(seed * 7919 + type);
		this.type = type;
		this.seed = r.Next(1000);
		look = r.Next(8);
		right = r.Next(2) == 1;
		W = w;
		wide = w > 236;
		box = (big ? 74 : 50) + r.Next(big ? 26 : 18);
		if (!wide)
			box = Math.Min(box, 66);
		lie = Book.Wide(type, box);
		// on a narrow note a long weapon lies above its name, there it can be as large as a sword
		if (!wide && lie > box)
			(lie, box, down) = (Math.Min(W * .68f, 136), 46, 52);
		GuideData.ByType.TryGetValue(type, out var e);
		eternity = ev || e is { ev: 1 };
		string title = Lang.GetItemNameValue(type);
		float want = (big ? 1.10f : .96f) + (float)r.NextDouble() * .12f;
		nameW = down > 0 ? W : W - lie - 12;
		nameX = right || down > 0 ? 0 : lie + 12;
		nameS = want * Math.Min(1, nameW / title.Split(' ').Max(q => Book.Width(q, want)));
		nl = nameS * 23;
		name = Fit(title, nameW, nameS);
		es = .84f + (float)r.NextDouble() * .08f;
		el = es * 23.4f;
		float y = down + name.Count * nl + 7 + (eternity ? 20 : 0);
		beside = wide;
		effX = beside ? nameX : 0;
		effW = beside ? nameW : W;
		effY = beside ? y : Math.Max(y, box + 6);
		kind = Fit(Info.Kind(type), effW, .80f);
		string said = Info.Effect(type);
		if (drop != null && Odds.Notes(drop, ev) is { Length: > 0 } when)
			said = When.Line(said) + (said.Length > 0 ? " " : "") + When.Line(when.StartsWith("если ") || when.StartsWith("if ") ? FargoGuide.T("DropsIf", when) : when);
		effect = Fit(said, effW, es);
		mark = Purpose.High(type, effW);
		y = effY + kind.Count * 18.4f + mark + effect.Count * el + 6;

		var recipe = drop == null && (e is { cr: 1 } || GuideData.Craft.Contains(type)) ? Pages.Here(type) : null;
		isize = 32 + r.Next(9);
		if (drop != null)
		{
			rate = Pages.Pct(drop.Rate) + (drop.Max > 1 ? drop.Min == drop.Max ? " ×" + drop.Max : $" ×{drop.Min}–{drop.Max}" : "");
			// what falls only under a condition is not promised
			remark = drop.When.Length > 0 ? null : drop.Rate >= .995f ? FargoGuide.T("Sure") : drop.Rate < .06f ? FargoGuide.T("Rare") : null;
			rowY = beside ? Math.Max(y, box + 4) : y;
			H = Math.Max(rowY + 24, box + 6) + 4;
			Tilt = Lean(this.seed, .022f);
			return;
		}
		if (recipe != null)
		{
			foreach (var q in recipe.requiredItem)
			{
				var v = GuideData.Variants(recipe, q.type).ToArray();
				ing.Add((v.Length > 12 ? v.Take(12).ToArray() : v, q.stack, v.Length > 1 && recipe.ProcessGroupsForText(q.type, out string g) ? GuideData.Group(g, v) : null));
			}
			foreach (var h in Sources.Hunt(type).Take(Math.Max(1, (int)(W / HW))))
				hunt.Add((h.npc, h.part, h.rate, Fit(Lang.GetItemNameValue(h.part) + ", " + Pages.Pct(h.rate), HW - 10, HS)));
		}
		else
		{
			mob = Sources.Drops(type) is { Count: > 0 } l ? l[0].npc : Sources.Shop(type);
			way = Fit(Info.Short(e is { HasSource: true } ? e.Lines[0] : GuideData.Source(type)), (mob > 0 ? W - 72 : effW - 6), WS);
		}
		rowY = Math.Max(y, wide && ing.Count == 0 && mob <= 0 ? y : beside ? Math.Max(y, box + 6) : y);
		y = rowY + (ing.Count > 0 ? (ing.Count + Per - 1) / Per * (isize + 6) + 6 : mob > 0 ? Math.Max(58, way.Count * WL + 6) : way.Count * WL + 2);
		huntY = y;
		if (hunt.Count > 0)
			y += 50 + hunt.Max(q => q.name.Count) * 17;
		H = Math.Max(box + 8, y) + 4;
		Tilt = Lean(this.seed, .020f);
	}

	private int Per => Math.Max(1, (int)((W - 4) / (isize + 8)));
	public override Vector2? Seat(int id) => id == type ? Center : null;
	public override IEnumerable<int> Things => new[] { type, -mob }.Concat(ing.Where(q => q.t.Length == 1).Select(q => q.t[0])).Concat(hunt.SelectMany(q => new[] { -q.npc, q.part }));

	public override void Draw(float x, float y)
	{
		float ix = right ? x + W - lie : x;
		var pen = Color.Lerp(Book.Accent, Book.Ink, .3f);
		if (look is 0 or 3 or 5)
			Book.Blot(ix - 9, y - 6, lie + 18, box + 14, seed, .32f);
		if (look is 1 or 5)
			Book.Shade(ix + 6, y + box - 9, lie - 14, 12, Book.Ink * .45f, seed);
		if (look is 2 or 6)
			Book.Ring(ix - 3, y - 2, lie + 6, box + 6, pen * .7f, 1.5f, seed);
		Book.Thing(type, ix, y, lie, box);
		float ny = y + down, nx = x + nameX, nw = name.Max(q => Book.Width(q, nameS));
		var nc = eternity ? Book.Teal : Book.Ink;
		for (int i = 0; i < name.Count; i++)
			Book.Text(name[i], nx + (right ? nameW - Book.Width(name[i], nameS) : 0) + (i * 5 + seed) % 4, ny - 2 + i * nl, nameS, nc);
		float ux = right ? nx + nameW - nw : nx, uy = ny + name.Count * nl + 1;
		if (look is 0 or 1 or 4 or 6)
			Book.Under(ux, uy, nw, nc == Book.Ink ? pen : nc, 1.6f, seed);
		else if (look == 7)
			Book.Frame(ux - 5, ny - 3, nw + 11, name.Count * nl + 3, pen, 1.4f, seed);
		else if (look == 3)
			Book.Line(new[] { new Vector2(ux - 2, uy + 1), new Vector2(ux + nw * .4f, uy - 1), new Vector2(ux + nw + 3, uy + 2) }, pen, 1.5f, seed);
		if (eternity)
		{
			string st = FargoGuide.T("Stamp");
			float sw = Book.Width(st, .72f), sx = right ? nx + nameW - sw - 6 : nx + 6, sy = uy + 5;
			Book.Text(st, sx, sy, .72f, Book.Teal);
			Book.Frame(sx - 5, sy - 1, sw + 10, 17, Book.Teal, 1.2f, seed);
		}
		for (int i = 0; i < effect.Count; i++)
			Book.Text(effect[i], x + effX + (i * 7 + seed) % 5 - 1, y + effY + kind.Count * 18.4f + mark + i * el, es, Book.Ink);
		Text(kind, x + effX, y + effY, .80f, 18.4f, Book.Teal);
		Purpose.Row(type, x + effX, y + effY + kind.Count * 18.4f, effW, seed);
		float ry = y + rowY;
		if (rate != null)
		{
			float w = Book.Width(rate, 1.12f), px = right ? x + 10 + seed % 20 : x + W - w - 14 - seed % 30;
			Book.Text(rate, px, ry - 2, 1.12f, Book.Accent);
			Book.Ring(px - 9, ry - 5, w + 18, 27, Book.Accent, 1.6f, seed);
			if (remark != null && W - w - 60 > Book.Width(remark, .80f))
			{
				float rx = right ? px + w + 22 : px - 22 - Book.Width(remark, .80f), t0 = Book.Th;
				Book.Th = t0 - .06f;
				Book.Text(remark, rx, ry + 1, .80f, Book.Red);
				Book.Under(rx, ry + 18, Book.Width(remark, .80f), Book.Red, 1.4f, seed);
				Book.Th = t0;
			}
			return;
		}
		float mx = right ? x + W - 58 : x + seed % 8;
		if (ing.Count > 0)
		{
			float left = right ? x + W - isize : x, dir = right ? -1 : 1;
			for (int i = 0; i < hunt.Count; i++)
			{
				var (npc, part, _, label) = hunt[i];
				float hx = right ? x + W - (i + 1) * HW : x + i * HW, hy = y + huntY + (i * 3 + seed) % 4;
				Book.Mob(npc, hx, hy, 48, 46, FargoGuide.T("DropsPart", Lang.GetItemNameValue(part)));
				Book.Arrow(hx + 50, hy + 24, hx + 78, hy + 24, (seed + i) % 2 == 0 ? .3f : -.3f, pen, 1.8f, seed + i);
				Book.Thing(part, hx + 80, hy + 6, 36, 36, max: 1.4f);
				Text(label, hx + 4, hy + 47, HS, 17, Book.Faded);
			}
			for (int i = 0; i < ing.Count; i++)
			{
				float qx = left + dir * (i % Per) * (isize + 8), qy = ry + i / Per * (isize + 6) + 3 * MathF.Sin(i * 2.3f + seed);
				Book.Thing(ing[i].t, qx, qy, isize, isize, ing[i].n, ing[i].note, false, 1.4f);
				if (i % Per > 0 && ing.Count < 7)
					Book.Text("+", qx + (right ? isize + 1 : -8), qy + 9, .80f, pen);
			}
			return;
		}
		if (mob <= 0)
		{
			for (int i = 0; i < way.Count; i++)
				Book.Text(way[i], x + effX + (i * 3 + seed) % 5, ry + i * WL, WS, Book.Faded);
			return;
		}
		Book.Mob(mob, mx, ry - 2, 56, 56, way.Count > 0 ? string.Join(" ", way) : null, flip: right);
		float tx = right ? x : mx + 66;
		for (int i = 0; i < way.Count; i++)
			Book.Text(way[i], tx + (right ? W - 68 - Book.Width(way[i], WS) : (i * 3 + seed) % 5), ry + Math.Max(0, (54 - way.Count * WL) / 2 - 2) + i * WL, WS, Book.Faded);
		if (beside)
			Book.Arrow(right ? mx + 30 : mx + 28, ry - 3, ix + box / 2, y + box + 3, right ? .3f : -.3f, pen, 1.9f, seed);
	}
}

/// <summary>Ingredient on the item card: the thing, its name and who drops it.</summary>
internal class Ingredient : Block
{
	private readonly int[] t;
	private readonly int n, mob, seed;
	private readonly List<string> name, src;
	/// <param name="quiet">The same words already stand beside another part of this recipe.</param>
	public Ingredient(Recipe r, Item q, int seed, float w, bool quiet = false)
	{
		this.seed = seed;
		W = w;
		t = GuideData.Variants(r, q.type).Take(14).ToArray();
		n = q.stack;
		name = Fit((t.Length > 1 && r.ProcessGroupsForText(q.type, out string g) ? GuideData.Group(g, t) : q.Name) + (n > 1 ? " ×" + n : ""), W - 72, .92f);
		string s = t.Length == 1 ? Info.Short(GuideData.Source(q.type)) : FargoGuide.T("AnyOf", t.Length);
		if (t.Length == 1 && GuideData.Recipes(q.type).Count == 0 | s.Length > 0)
			mob = Sources.Drops(q.type) is { Count: > 0 } l ? l[0].npc : 0;
		if (quiet)
			(s, mob) = ("", 0);
		else
		if (s.Length == 0 && GuideData.Recipes(q.type).Count > 0)
			s = FargoGuide.T("Craftable");
		src = Fit(s, W - 72, .80f);
		H = Math.Max(60, name.Count * 21 + src.Count * 18.6f + 6) + (mob > 0 ? 40 : 0) + 8;
		Tilt = Lean(seed, .026f);
	}
	public override void Draw(float x, float y)
	{
		Book.Blot(x - 6, y - 5, 66, 64, seed, .28f);
		Book.Thing(t, x, y, 54, 54);
		Text(name, x + 72, y - 2, .92f, 21, t.Sum(Book.Owned) >= n ? Book.Green : Book.Ink);
		Text(src, x + 72, y + name.Count * 21, .80f, 18.6f, Book.Faded);
		if (mob <= 0)
			return;
		Book.Mob(mob, x + 84, y + H - 58, 60, 48);
		Book.Arrow(x + 82, y + H - 30, x + 28, y + 58, .3f, Book.Accent, 1.7f, seed);
	}
}

/// <summary>
/// Gear for the fight. Leonardo's figure holds it in six hands, as a pen drawing or in pixels,
/// or the player's own character stands in front of a scenery with the things around. A click changes the view.
/// </summary>
internal class Wear : Block
{
	/// <summary>Palms of the figure as parts of its picture, left ones first, from top to bottom.</summary>
	private static readonly Vector2[] hands = { new(.1285f, .0623f), new(.0740f, .2700f), new(.1147f, .4186f), new(.8715f, .0623f), new(.9260f, .2700f), new(.8853f, .4186f) };
	private const float S = .80f, L = 17.8f;
	private readonly (string cat, int[] t)?[] slot = new (string, int[])?[6];
	private readonly List<string>[] notes = new List<string>[6], brief = new List<string>[6];
	private readonly string[] names = new string[6], first = new string[6];
	private readonly float[] sizes = new float[6], small = new float[6];
	private readonly int[] place = new int[6];
	private readonly int seed;
	/// <summary>The side where the second thing must stay right under the first one.</summary>
	private readonly int tied = -1;
	private readonly string theme;
	private readonly Heading head, side;

	/// <summary>Places of the notes around the figure: x, y and width.</summary>
	private static readonly Vector3[] around = { new(2, 224, 146), new(2, 304, 106), new(6, 424, 202), new(290, 224, 144), new(326, 304, 108), new(228, 424, 204) };

	public Wear(List<(string cat, int[] t)> sets, int seed, string theme)
	{
		this.seed = seed;
		this.theme = theme;
		head = new Heading(FargoGuide.T("Wear"), .44f, seed / 5 * 5 + seed % 2 * 2, 190);
		side = new Heading(FargoGuide.T("Wear"), .50f, seed, 200);
		H = Page.Height;
		// boots go to the lower hands, weapons to the right ones
		int[] Want(string cat) => cat == "movement" ? new[] { 2, 5 } : cat == "combat" ? new[] { 0, 1 } : new[] { 3, 4 };
		foreach (var q in sets.Take(6))
			slot[Want(q.cat).Concat(Enumerable.Range(0, 6)).First(k => slot[k] == null)] = q;
		// the Wizard Enchantment strengthens what stands right under it, so an enchantment has to stand there
		int wizard = Array.FindIndex(slot, q => q is { } v && GuideData.ByType.TryGetValue(v.t[0], out var e) && e.id == "FargowiltasSouls/WizardEnchant");
		int side2 = wizard < 3 ? 0 : 3, pupil = wizard < 0 ? -1 : Array.FindIndex(slot, q => q is { } v && GuideData.ByType.TryGetValue(v.t[0], out var e) && e.c == "ench" && e.id != "FargowiltasSouls/WizardEnchant");
		if (pupil >= 0)
		{
			(slot[wizard], slot[side2]) = (slot[side2], slot[wizard]);
			if (pupil == side2)
				pupil = wizard;
			(slot[pupil], slot[side2 + 1]) = (slot[side2 + 1], slot[pupil]);
			tied = side2;
		}
		static string What((string cat, int[] t) v) => Info.Effect(v.t[0]) is { Length: > 0 } q ? q : FargoGuide.T("Rec_" + v.cat);
		// a hand and its note have the same number, so the letters go from top to bottom; a long note moves to a roomier place together with its hand
		foreach (int from in new[] { 0, 3 })
			Seat(from, i => slot[from + i] is { } v ? What(v) : null);
		for (int i = 0; i < 6; i++)
		{
			if (slot[i] is not { } v)
				continue;
			string name = Lang.GetItemNameValue(v.t[0]), what = What(v);
			first[i] = Gate.Word(v.t[0]);
			sizes[i] = S;
			notes[i] = Fit(what, around[place[i]].Z - 22, ref sizes[i], Room(place[i]));
			names[i] = name;
			small[i] = .80f;
			brief[i] = Fit(what, 152, ref small[i], 3);
		}
	}

	public override void Draw(float x, float y)
	{
		var look = GuideConfig.Instance.GearFigure;
		if (look == Figure.Hero && !Book.HeroBroken)
			Hero(x, y);
		else
			Six(x, y, look == Figure.Pixels);
	}

	/// <summary>How many lines a place holds: at the left the foot of the figure stands in the way.</summary>
	private static int Room(int place) => place switch { 2 or 5 => 3, 4 => 6, _ => 4 };

	/// <summary>Shares three places of one side so that no note has to be written small. The usual order stays when everything fits.</summary>
	private void Seat(int from, Func<int, string> what)
	{
		float best = 1e9f;
		foreach (var order in new[] { new[] { 0, 1, 2 }, new[] { 1, 0, 2 }, new[] { 0, 2, 1 }, new[] { 2, 1, 0 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 } })
		{
			if (from == tied && order[1] != order[0] + 1)
				continue;
			float cost = 0;
			for (int i = 0; i < 3; i++)
				if (what(i) is { } s)
				{
					float z = S;
					Fit(s, around[from + order[i]].Z - 22, ref z, Room(from + order[i]));
					cost += S - z;
				}
			if (cost >= best - .001f)
				continue;
			best = cost;
			for (int i = 0; i < 3; i++)
				place[from + i] = from + order[i];
		}
	}

	/// <summary>A click on the figure shows the next view.</summary>
	private static void Switch(float x, float y, float w, float h)
	{
		if (Book.Hover != 0 || !Book.In(x, y, w, h))
			return;
		Book.HoverText = FargoGuide.T("OtherFigure");
		if (!Book.Clicked())
			return;
		var c = GuideConfig.Instance;
		c.GearFigure = (Figure)(((int)c.GearFigure + 1) % 3);
		c.SaveChanges(null, null, true, false);
	}

	private void Six(float x, float y, bool pixels)
	{
		var tex = Book.Tex(pixels ? "Man/Pixel" : "Man/Ink");
		var size = new Vector2(1, tex.Height / (float)tex.Width) * 372;
		if (pixels)
			size *= Book.Whole(size.X / tex.Width) / (size.X / tex.Width);
		float ox = x + (Page.Width - size.X) / 2, oy = y + 14;
		Book.Blot(ox + 60, oy + 50, size.X - 120, 300, seed, .20f);
		if (pixels)
			Book.Pixels(tex, null, ox + size.X / 2, oy + size.Y / 2, size.X + .1f, size.Y + .1f, shade: false);
		else
			Book.Img(tex, ox, oy, size.X, size.Y, Color.White);
		Book.Th = head.Tilt * .5f;
		Book.Pivot = new Vector2(x + Page.Width / 2, y);
		head.Draw(x + (Page.Width - head.W) / 2, y - 12);
		Book.Th = 0;
		for (int i = 0; i < 6; i++)
		{
			if (slot[i] is not { } v)
				continue;
			bool right = i > 2;
			var h = new Vector2(ox, oy) + hands[place[i]] * size;
			Book.Ring(h.X - 27, h.Y - 27, 54, 54, Book.Accent, 1.8f, i + 2);
			Book.Thing(v.t[0], h.X - 23, h.Y - 23, 46, 46, first: first[i]);
			// letters tie the things to the notes
			string k = (FargoGuide.Russian ? "АБВГДЕ" : "ABCDEF")[place[i]].ToString();
			Book.Text(k, h.X + (right ? first[i] != null ? 33 : 22 : -34), h.Y - 32, .95f, Book.Accent);
			float tx = x + around[place[i]].X, ty = y + around[place[i]].Y + (i * 7 + seed) % 5;
			Book.Text(k, tx + 3, ty - 1, .95f, Book.Accent);
			Book.Ring(tx - 2, ty - 3, 20, 21, Book.Accent, 1.2f, i);
			for (int q = 0; q < notes[i].Count; q++)
				Book.Text(notes[i][q], tx + 22 + (q * 3 + i) % 3, ty + q * L * sizes[i] / S, sizes[i], Book.Ink);
		}
		Switch(ox + size.X * .30f, oy + size.Y * .10f, size.X * .40f, size.Y * .86f);
	}

	private void Hero(float x, float y)
	{
		const float cx = 100, feet = 400;
		// scenery of the chapter behind the character: a painted patch, a ring and the ground
		Book.Blot(x - 12, y + 74, 224, 350, seed, .50f);
		Book.Soft($"Back/{theme}{seed % 4}", x - 16, y + 62, 236, 366, Book.Haze);
		Book.Soft($"Back/{theme}{seed % 4}", x - 16, y + 62, 236, 366, Book.Haze * .7f);
		Book.Ring(x + cx - 88, y + 116, 176, 176, Book.Accent * .8f, 2f, seed, 1.06f);
		Book.Ring(x + cx - 80, y + 125, 160, 160, Book.Ink * .35f, 1.2f, seed + 3, .96f);
		for (int i = 0; i < 5; i++)
			Book.Line(new[] { new Vector2(x + cx - 78 + i * 9 + seed % 5, y + feet + 1 + i * 4), new Vector2(x + cx + 74 - i * 13, y + feet + i * 4 - 1) }, Book.Ink * (.75f - i * .11f), 1.9f - i * .2f, seed + i);
		Book.Hero(x + cx, y + feet, 5.8f);
		Book.Th = side.Tilt;
		Book.Pivot = new Vector2(x, y);
		side.Draw(x, y);
		Book.Th = 0;
		// protection first, then weapons, boots at the bottom: arrows do not cross
		int row = 0;
		foreach (int i in new[] { 0, 1, 3, 4, 2, 5 })
		{
			if (slot[i] is not { } v)
				continue;
			float bend = MathF.Sin((row + .5f) / 6 * MathF.PI) * 24, ix = x + 196 + bend + (row * 5 + seed) % 7 - 3, iy = y + 26 + row * 75 + (row * 3 + seed) % 6;
			Book.Ring(ix, iy, 54, 54, Book.Accent, 1.8f, i + 2);
			Book.Thing(v.t[0], ix + 4, iy + 4, 46, 46, first: first[i]);
			var to = v.cat == "movement" ? new Vector2(cx + 42, feet - 26) : v.cat == "combat" ? new Vector2(cx + 48, feet - 128) : new Vector2(cx + 54, feet - 88);
			if (row is 1 or 2 or 4)
				Book.Arrow(ix - 5, iy + 30, x + to.X + 8, y + to.Y, row < 3 ? .20f : -.20f, Book.Accent * .8f, 1.7f, i);
			float w = Page.Width - (ix - x) - 62;
			Book.Text(names[i], ix + 61, iy + 1, Math.Min(.92f, .92f * w / Math.Max(1, Book.Width(names[i], .92f))), Book.Accent);
			for (int q = 0; q < brief[i].Count; q++)
				Book.Text(brief[i][q], ix + 61 + (q * 3 + i) % 4, iy + 21 + q * 21.5f * small[i], Math.Min(small[i], small[i] * w / Math.Max(1, Book.Width(brief[i][q], small[i]))), Book.Ink);
			row++;
		}
		Switch(x + 8, y + 100, 180, 310);
	}
}

/// <summary>Potions on a wooden shelf.</summary>
internal class Shelf : Block
{
	private readonly List<int> l;
	private readonly int per;
	public Shelf(List<int> l, float w)
	{
		this.l = l;
		W = w;
		Tilt = Lean(l.Count, .02f);
		per = Math.Clamp((int)((w - 40) / 46), 1, l.Count);
		if (l.Count > per)
			per = (l.Count + (l.Count + per - 1) / per - 1) / ((l.Count + per - 1) / per);
		H = (l.Count + per - 1) / per * 78 + 4;
	}
	public override void Draw(float x, float y)
	{
		for (int r = 0; r * per < l.Count; r++)
		{
			int n = Math.Min(per, l.Count - r * per);
			float by = y + r * 78 + 58, step = (W - 46) / per, x0 = x + 23 + r % 2 * 8;
			Book.Blot(x + 6, by - 52, W - 12, 72, r + 1, .24f);
			var c = Book.Ink;
			Book.Line(new[] { new Vector2(x + 6, by), new Vector2(x + W - 8, by + 1) }, c, 2.1f, r);
			Book.Line(new[] { new Vector2(x + 9, by + 8), new Vector2(x + W - 5, by + 9) }, c, 1.7f, r + 2);
			Book.Line(new[] { new Vector2(x + 6, by - 1), new Vector2(x + 9, by + 9) }, c, 1.7f, r);
			Book.Line(new[] { new Vector2(x + W - 8, by), new Vector2(x + W - 5, by + 10) }, c, 1.7f, r);
			foreach (float q in new[] { 40f, W - 52 })
				Book.Line(new[] { new Vector2(x + q, by + 9), new Vector2(x + q + 2, by + 21), new Vector2(x + q + 13, by + 10) }, c, 1.6f, (int)q);
			Book.Shade(x + 60, by + 11, W - 130, 6, c * .4f, r);
			for (int i = 0; i < n; i++)
				Book.Thing(l[r * per + i], x0 + i * step, by - 54, step - 4, 53, sit: true, max: 1.7f);
		}
	}
}

/// <summary>
/// A collection of small things. All of them look equally large and stand at equal distances; how they are kept changes from page to page:
/// hung on a string or laid on a shelf.
/// </summary>
internal class Scatter : Block
{
	private readonly List<(int[] t, string note)> l;
	private readonly int per, rows, kind, seed;
	private readonly float size, step, high, x0;
	private const float Gap = 13;
	public Scatter(IEnumerable<(int[], string)> l, float size = 48, float w = Page.Width)
	{
		this.l = l.ToList();
		this.size = size;
		int n = this.l.Count;
		seed = this.l.Sum(q => q.t[0]);
		int most = Math.Max(1, (int)((w - 6 + Gap) / (size + Gap)));
		// rows of the same length, never one lonely thing on the last of them
		rows = (n + most - 1) / most;
		per = Math.Min(most, (n + rows - 1) / rows);
		step = size + Gap;
		kind = n < 3 ? 3 : (seed + n) % 2;
		high = size + (kind == 0 ? 25 : kind == 1 ? 19 : 14);
		W = Math.Min(w, per * step - Gap + 12);
		x0 = (W - (per * step - Gap)) / 2;
		H = rows * high + (kind == 0 ? 8 : 4);
		Tilt = Lean(seed, .012f);
	}
	public override IEnumerable<int> Things => l.SelectMany(q => q.t);
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public override void Draw(float x, float y)
	{
		for (int r = 0; r < rows; r++)
		{
			int from = r * per, n = Math.Min(per, l.Count - from);
			// a shorter last row stands in the middle
			float left = x + x0 + (per - n) * step / 2, top = y + r * high, right = left + n * step - Gap;
			if (kind == 0)
			{
				// a string between two pins, it sags a little under the weight
				float Sag(float q) => top + 5 + 9 * (1 - MathF.Pow((q - (left + right) / 2) / ((right - left) / 2 + 12), 2));
				Book.Line(Enumerable.Range(0, 15).Select(i => { float q = MathHelper.Lerp(left - 9, right + 9, i / 14f); return new Vector2(q, Sag(q)); }).ToList(), Book.Ink * .75f, 1.4f, seed + r, .3f);
				foreach (float q in new[] { left - 9, right + 9 })
					Book.Ring(q - 2.5f, Sag(q) - 2.5f, 5, 5, Book.Accent, 1.8f, r, 1.5f);
				for (int i = 0; i < n; i++)
				{
					float cx = left + i * step + size / 2;
					Book.Line(new[] { new Vector2(cx, Sag(cx)), new Vector2(cx, Sag(cx) + 6) }, Book.Ink * .7f, 1.2f, i, .2f);
				}
			}
			else if (kind == 1)
			{
				float by = top + size + 5;
				Book.Line(new[] { new Vector2(left - 7, by), new Vector2((left + right) / 2, by + 1), new Vector2(right + 7, by - .5f) }, Book.Ink * .8f, 1.6f, seed + r, .6f);
				Book.Line(new[] { new Vector2(left - 5, by + 5), new Vector2(right + 5, by + 4.5f) }, Book.Ink * .5f, 1.1f, seed + r + 3, .6f);
				for (int i = 0; i < 2; i++)
					Book.Line(new[] { new Vector2(i == 0 ? left + 4 : right - 4, by + 5), new Vector2(i == 0 ? left + 4 : right - 4, by + 11), new Vector2(i == 0 ? left + 11 : right - 11, by + 5) }, Book.Ink * .5f, 1.1f, i, .3f);
			}
			for (int i = 0; i < n; i++)
			{
				var (t, note) = l[from + i];
				float ix = left + i * step, iy = top + (kind == 0 ? 5 + 9 * (1 - MathF.Pow((ix + size / 2 - (left + right) / 2) / ((right - left) / 2 + 12), 2)) + 5 : kind == 1 ? 1 : 3);
				Book.Thing(t, ix + 3, iy + 3, size - 6, size - 6, 1, note);
			}
		}
	}
}

/// <summary>Line of the table of contents.</summary>
internal class ContentsLine : Block
{
	private readonly int c;
	public ContentsLine(int c) { this.c = c; H = 34; Tilt = Lean(c + 2, .010f); }
	public override void Draw(float x, float y)
	{
		var ch = GuideData.Chapters[c];
		bool open = Progress.Unlocked(c), done = ch.ev < 2 && Progress.Done(ch), h = open && Book.In(x, y, Page.Width, 35);
		if (h)
			Book.Img(Book.Tex("Pixel"), x - 4, y, Page.Width + 8, 35, new Color(220, 90, 140) * .20f);
		if (open)
			Book.Icon(c, x + 18, y + 16, 36);
		string s = open ? ch.Name : "? ? ?";
		Book.Text(s, x + 44, y + 5, 1f, open ? c == Book.CurrentChapter() ? Book.Red : Book.Ink : Book.Faded * .6f);
		float a = x + 53 + Book.Width(s, 1f), b = x + 398;
		if (open && ch.ev == 1 && RoadMap.Need(ch.k) is { } need)
		{
			string word = RoadMap.Word(need);
			b -= Book.Width(word, .80f) + 8;
			Book.Text(word, b + 6, y + 8, .80f, RoadMap.Paint(need));
		}
		for (float q = a; q < b; q += 9)
			Book.Img(Book.Tex("Pixel"), q, y + 23, 3, 2, Book.Faded * .45f);
		if (done && open)
			Book.Medal("Done", x + 418, y + 17, Color.White);
		else if (open && Hints.Why(c) is { } why)
		{
			Book.Medal("Hint", x + 418, y + 17, Color.White);
			if (h)
				Book.HoverText = FargoGuide.T(why);
		}
		if (h && Book.Clicked())
			Book.Lead2(c);
	}
}

internal class Toggle : Block
{
	private readonly string text;
	private readonly Func<bool> get;
	private readonly Action flip;
	public Toggle(string text, Func<bool> get, Action flip) { this.text = text; this.get = get; this.flip = flip; H = 36; }
	public override void Draw(float x, float y)
	{
		bool h = Book.In(x, y, Page.Width, 34);
		Book.Frame(x + 2, y + 2, 26, 26, h ? Book.Red : Book.Ink, 1.9f, 3);
		if (get())
			Book.Img(Book.Tex("Check"), x + 4, y + 4, 28, 22.4f, Color.White);
		Book.Text(text, x + 41, y + 5, .94f, h ? Book.Red : Book.Ink);
		if (h && Book.Clicked())
			flip();
	}
}

/// <summary>A line of the pen that does something when it is clicked.</summary>
internal class Command : Block
{
	private readonly string text;
	private readonly Action run;
	private readonly float s;
	public Command(string text, Action run, float w) { this.text = text; this.run = run; W = w; H = 32; s = Math.Min(.94f, .94f * w / Book.Width(text, .94f)); }
	public override void Draw(float x, float y)
	{
		float w = Book.Width(text, s);
		bool h = Book.In(x - 2, y, w + 4, 28);
		Book.Text(text, x, y + 2, s, h ? Book.Red : Book.Accent);
		Book.Under(x, y + 25, w, (h ? Book.Red : Book.Accent) * .7f, h ? 1.9f : 1.2f, 4);
		if (h && Book.Clicked())
			run();
	}
}

/// <summary>Large item.</summary>
internal class CardArt : Block
{
	private readonly int type;
	public CardArt(int type) { this.type = type; H = 150; }
	public override void Draw(float x, float y)
	{
		Book.Blot(x + 110, y - 8, 216, 158, type, .46f);
		Book.Shade(x + 158, y + 128, 120, 12, Book.Ink * .5f, type);
		Book.Thing(type, x + 128, y, 180, 136, max: 5);
	}
}

