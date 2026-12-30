using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

public class FaunaSystem : ModSystem
{
	public override void PostSetupRecipes()
	{
		if (!Main.dedServ)
			Fauna.Load(Mod);
	}
}

/// <summary>What the game keeps in no table: from which victory on a creature comes, how often, how a resident moves in. Checked by hand against the code that spawns creatures.</summary>
internal static class Fauna
{
	internal class Townie { public int Item; public string Come, Use; public bool House; }
	internal class Limb { public int Npc, Count; public string[] T; public string Name => Lesson.In(T); }

	private static readonly Dictionary<int, string> stage = new(), helper = new();
	private static readonly Dictionary<int, string[]> say = new(), early = new(), kin = new();
	private static readonly Dictionary<int, int> wave = new(), grade = new();
	private static readonly Dictionary<int, int[]> tiers = new();
	private static readonly Dictionary<int, (int item, string[] come, string[] use, bool house)> town = new();
	private static readonly Dictionary<int, List<Limb>> parts = new();
	private static readonly Dictionary<string, string[]> when = new();

	private static int Id(JsonElement e) => e.ValueKind == JsonValueKind.Number ? e.GetInt32() : ModContent.TryFind(e.GetString(), out ModNPC m) ? m.Type : 0;
	private static int Item(JsonElement e) => e.ValueKind == JsonValueKind.Number ? e.GetInt32() : ModContent.TryFind(e.GetString(), out ModItem m) ? m.Type : 0;
	private static string[] Pair(JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray().Select(q => q.GetString()).ToArray() : null;

	public static void Load(Mod mod)
	{
		foreach (var d in new System.Collections.IDictionary[] { stage, helper, say, early, kin, wave, grade, tiers, town, parts, when })
			d.Clear();
		using var doc = JsonDocument.Parse(mod.GetFileBytes("Assets/beasts.json"));
		var r = doc.RootElement;
		foreach (var q in r.GetProperty("stage").EnumerateObject())
			foreach (var n in q.Value.EnumerateArray())
				stage[Id(n)] = q.Name;
		foreach (var q in r.GetProperty("helper").EnumerateArray())
			foreach (var n in q.GetProperty("n").EnumerateArray())
				helper[Id(n)] = q.GetProperty("k").GetString();
		foreach (var (name, to) in new[] { ("say", say), ("early", early) })
			foreach (var q in r.GetProperty(name).EnumerateArray())
				foreach (var n in q.GetProperty("n").EnumerateArray())
					to[Id(n)] = Pair(q.GetProperty("t"));
		foreach (var q in r.GetProperty("kin").EnumerateArray())
			kin[Id(q.GetProperty("n"))] = Pair(q.GetProperty("t"));
		foreach (var (name, to) in new[] { ("wave", wave), ("grade", grade) })
			foreach (var q in r.GetProperty(name).EnumerateObject())
				to[int.Parse(q.Name)] = q.Value.GetInt32();
		foreach (var q in r.GetProperty("tiers").EnumerateArray())
		{
			var l = q.EnumerateArray().Select(Id).ToArray();
			foreach (int n in l)
				tiers[n] = l;
		}
		foreach (var q in r.GetProperty("town").EnumerateArray())
			town[Id(q.GetProperty("n"))] = (Item(q.GetProperty("i")), Pair(q.GetProperty("come")), Pair(q.GetProperty("use")), q.GetProperty("house").GetInt32() > 0);
		foreach (var q in r.GetProperty("parts").EnumerateObject())
			if ((int.TryParse(q.Name, out int id) ? id : ModContent.TryFind(q.Name, out ModNPC m) ? m.Type : 0) is > 0 and var boss)
				parts[boss] = q.Value.EnumerateArray().Select(p => new Limb { Npc = Id(p[0]), Count = p[1].GetInt32(), T = new[] { p[2].GetString(), p[3].GetString() } }).Where(p => p.Npc > 0).ToList();
		foreach (var q in r.GetProperty("when").EnumerateObject())
			when[q.Name] = Pair(q.Value);
	}

	/// <summary>Names of things and creatures inside a text always are the ones the game uses.</summary>
	private static string Read(string[] t) => t == null ? null : Regex.Replace(Lesson.In(t), @"\{([in]):(\d+)\}", m => m.Groups[1].Value == "i" ? Lang.GetItemNameValue(int.Parse(m.Groups[2].Value)) : Lang.GetNPCNameValue(int.Parse(m.Groups[2].Value)));

	public static string Stage(int npc) => stage.GetValueOrDefault(npc);
	public static string Boss(int npc) => helper.GetValueOrDefault(npc);
	public static string Say(int npc) => Read(say.GetValueOrDefault(npc));
	public static string Early(int npc) => Read(early.GetValueOrDefault(npc));
	public static string Kin(int netId) => Read(kin.GetValueOrDefault(netId));
	public static int Wave(int npc) => wave.GetValueOrDefault(npc);
	public static int Grade(int npc) => grade.GetValueOrDefault(npc, 3);
	public static int[] Tiers(int npc) => tiers.GetValueOrDefault(npc);
	public static List<Limb> Limbs(int npc) => parts.GetValueOrDefault(npc);
	public static Townie Town(int npc) => town.TryGetValue(npc, out var q) ? new Townie { Item = q.item, Come = Read(q.come), Use = Read(q.use), House = q.house } : null;

	/// <summary>The name in the middle of a sentence of the game.</summary>
	private static string Core(string s, string ru, string en, string after)
	{
		foreach (string p in new[] { ru, en })
			if (s.StartsWith(p))
				s = s[p.Length..];
		return s.EndsWith(after) ? s[..^after.Length] : s;
	}

	/// <summary>Condition of a shop in a few words. Null when it says nothing in an ordinary world.</summary>
	public static string When(Condition c)
	{
		string key = c.Description.Key, full = Info.Dots(c.Description.Value).TrimEnd('.');
		if (when.TryGetValue(key, out var t))
			return Lesson.In(t) is { Length: > 0 } s ? s : null;
		string n = Regex.Match(full, @"\d+").Value;
		switch (key)
		{
			case "Conditions.GolfScoreOver": return FargoGuide.T("Beast2Golf", n);
			case "Conditions.BestiaryPercentage": return FargoGuide.T("Beast2Bestiary", n);
			case "Conditions.BestiaryFull": return FargoGuide.T("Beast2Bestiary", 100);
			case "Conditions.PlayerCarriesItem": return FargoGuide.T("Beast2IfCarry", Core(full, "Когда в инвентаре находится ", "When the player has ", " in their inventory"));
			case "Conditions.NpcIsPresent": return FargoGuide.T("Beast2IfThere", Core(full, "Когда в мире присутствует ", "When the ", " is present"));
		}
		return full.Replace(", В сложном режиме", ", в хардмоде").Replace(", In hardmode", ", in Hardmode").Replace(", После победы над ", " и ").Replace(", After defeating ", " and ").Replace("After defeating Eater", "After defeating the Eater").Replace("After defeating Brain", "After defeating the Brain");
	}
}

/// <summary>Numbers of a creature in every difficulty: the game itself is asked, once for each of them.</summary>
internal static class Tally
{
	internal readonly record struct Set(int Life, int Armor, int Damage, int Coins, float Push);
	/// <summary>Ordinary world, Expert, Master and Eternity Mode.</summary>
	public const int Classic = 0, Expert = 1, Master = 2, Eternity = 3;

	private static readonly Dictionary<(int, int), Set> memo = new();
	private static string built;
	private static PropertyInfo mode;
	private static bool looked;

	private static PropertyInfo Mode()
	{
		if (!looked)
		{
			looked = true;
			if (ModLoader.TryGetMod("FargowiltasSouls", out var m) && m.Code.GetType("FargowiltasSouls.Core.ModeHandler")?.GetProperty("EternityMode", BindingFlags.Static | BindingFlags.Public) is { CanRead: true, CanWrite: true } p && p.PropertyType == typeof(bool))
				mode = p;
		}
		return mode;
	}
	public static bool HasEternity => Mode() != null;

	/// <summary>The difficulty of this world, -1 for a journey.</summary>
	public static int Now => Progress.Eternity ? Eternity : Main.GameMode is >= 0 and <= 2 ? Main.GameMode : -1;

	/// <param name="npc">A type, or a number below zero for a colour or a size of it.</param>
	public static Set Of(int npc, int hard)
	{
		// strong creatures of Hardmode make weak ones stronger in Expert, so the numbers follow the world
		string key = $"{Main.hardMode}{NPC.downedPlantBoss}{Main.GameMode}{Main.worldID}";
		if (built != key)
		{
			built = key;
			memo.Clear();
		}
		if (memo.TryGetValue((npc, hard), out var s))
			return s;
		bool was = Progress.Eternity, other = Mode() != null && was != (hard == Eternity);
		try
		{
			if (other)
				mode.SetValue(null, hard == Eternity);
			s = Ask(npc, hard == Master || hard == Eternity && Main.GameMode == 2 ? GameModeData.MasterMode : hard == Classic ? GameModeData.NormalMode : GameModeData.ExpertMode);
		}
		catch
		{
			var n = ContentSamples.NpcsByNetId[npc];
			s = new Set(n.lifeMax, n.defense, n.damage, (int)n.value, n.knockBackResist);
		}
		finally
		{
			if (other)
			{
				mode.SetValue(null, was);
				// Eternity Mode has sprites of its own: the ones of this world are put back
				try { Ask(npc, GameModeData.NormalMode); }
				catch { }
			}
		}
		return memo[(npc, hard)] = s;
	}

	private static Set Ask(int npc, GameModeData data)
	{
		var n = new NPC();
		n.SetDefaults(npc, new NPCSpawnParams { gameModeData = data, playerCountForMultiplayerDifficultyOverride = 1 });
		return new Set(n.lifeMax, n.defense, n.damage, (int)n.value, n.knockBackResist);
	}

	/// <summary>Numbers of this world.</summary>
	public static Set Here(int npc) => Of(npc, Now < 0 ? Classic : Now);

	private static readonly System.Globalization.CultureInfo russian = new("ru-RU");
	/// <summary>Russian writes four digits together and five of them with a gap. The gap is an ordinary space: the letters of the book have no narrower one.</summary>
	public static string Num(int v) => v < (FargoGuide.Russian ? 10000 : 1000) ? v.ToString() : v.ToString("N0", FargoGuide.Russian ? russian : System.Globalization.CultureInfo.InvariantCulture).Replace('\u00a0', ' ').Replace('\u202f', ' ');
}

internal static partial class Book
{
	/// <summary>Small sign from the game itself: a heart, a shield, a sword, a fist and the four coins.</summary>
	public static void Stat(string name, float cx, float cy, float size)
	{
		Texture2D It(int id) => Measure.Ready(TextureAssets.Item[id]);
		var t = name switch
		{
			"HP" => TextureAssets.Heart.Value, "Defense" => TextureAssets.Extra[ExtrasID.DefenseShield].Value, "Attack" => It(ItemID.IronShortsword), "Knockback" => It(ItemID.TitanGlove),
			"Platinum" => It(ItemID.PlatinumCoin), "Gold" => It(ItemID.GoldCoin), "Silver" => It(ItemID.SilverCoin), _ => It(ItemID.CopperCoin),
		};
		Pixels(t, null, cx, cy, size, size, 2, null, false);
	}

	private static readonly (string sign, int worth)[] purse = { ("Platinum", 1000000), ("Gold", 10000), ("Silver", 100), ("Copper", 1) };
	private static List<(string sign, int n)> Purse(int v) => purse.Select(p => (p.sign, n: p.worth == 1000000 ? v / p.worth : v / p.worth % 100)).Where(p => p.n > 0).Take(2).ToList();
	private const float Coin = 11;
	/// <summary>Width of a sum written with coins.</summary>
	public static float Sum(int v, float scale) => Purse(v) is { Count: > 0 } l ? l.Sum(p => Width(p.n.ToString(), scale) + Coin + 3) + (l.Count - 1) * 3 : 0;
	/// <summary>A sum with small coins instead of words.</summary>
	public static void Coins(int v, float x, float y, float scale, Color c)
	{
		foreach (var (sign, n) in Purse(v))
		{
			Text(n.ToString(), x, y, scale, c);
			x += Width(n.ToString(), scale) + 2;
			Stat(sign, x + Coin / 2, y + 11.5f * scale, Coin);
			x += Coin + 4;
		}
	}

	/// <summary>One part of a boss. Eternity Mode has sheets of its own for some of them, those are cut in another way, so the picture of the game itself is shown.</summary>
	public static void Limb(int npc, float x, float y, float w, float h)
	{
		if (npc < NPCID.Count)
		{
			var t = Main.Assets.Request<Texture2D>("Images/NPC_" + npc, AssetRequestMode.ImmediateLoad).Value;
			var now = Measure.Ready(TextureAssets.Npc[npc]);
			if (t.Width != now.Width || t.Height != now.Height)
			{
				Pixels(t, new Rectangle(0, 0, t.Width, t.Height / Math.Max(1, Main.npcFrameCount[npc])), x + w / 2, y + h / 2, w, h, 3);
				return;
			}
		}
		Mob(npc, x, y, w, h, link: false, exact: true);
	}

	/// <summary>A colour of a creature that shares its sprite with others: green, purple or red slime.</summary>
	public static void Tinted(int netId, float x, float y, float w, float h)
	{
		var s = ContentSamples.NpcsByNetId[netId];
		var t = Skin(s.type, out bool whole);
		var src = whole ? t.Bounds : Moving(s.type, t);
		Pixels(t, src, x + w / 2, y + h / 2, w, h, 3);
		if (s.color != default)
			Pixels(t, src, x + w / 2, y + h / 2, w, h, 3, s.color, false);
	}
}

/// <summary>Little table of strength: life, defense and damage, a line for every difficulty, for every part of a boss or for every grade of an enemy.</summary>
internal class Strength : Block
{
	internal record struct Line(string Name, Tally.Set S, bool Now = false, int Npc = 0);
	private static readonly string[] signs = { "HP", "Defense", "Attack" };
	private readonly List<Line> l;
	private readonly List<string[]> cells;
	private readonly List<(string sign, List<string> text, int coins)> more = new();
	private readonly float[] at = new float[3];
	private readonly float left, row, s;
	/// <summary>Three columns, or two when nobody here hurts by touch: a column of zeros looks like a mistake.</summary>
	private readonly int seed, columns;
	private const float NS = .84f, MS = .84f, ML = 19.4f, Top = 25;
	public override IEnumerable<int> Things => l.Where(q => q.Npc > 0).Select(q => -q.Npc);

	private static string[] Cells(Line q) => new[] { Tally.Num(q.S.Life), Tally.Num(q.S.Armor), Tally.Num(q.S.Damage) };

	/// <summary>Width with which nothing has to be made smaller.</summary>
	public static float Need(List<Line> l) => Name(l) + Enumerable.Range(0, 3).Sum(i => Col(l, i, .90f)) + 2;
	private static float Name(List<Line> l) => l.Max(q => q.Name == null ? 0 : Book.Width(q.Name, NS) + 10) + (l.Any(q => q.Npc > 0) ? 38 : 0);
	private static float Col(List<Line> l, int i, float s) => Math.Max(30, l.Max(q => Book.Width(Cells(q)[i], s)) + 12);
	private float Fits(float s) => left + Enumerable.Range(0, 3).Sum(i => Col(l, i, s));

	public Strength(List<Line> l, float w, int seed, IEnumerable<(string sign, string text, int coins)> notes = null)
	{
		this.l = l;
		this.seed = seed;
		cells = l.Select(Cells).ToList();
		columns = l.All(q => q.S.Damage == 0) ? 2 : 3;
		left = Name(l);
		s = .90f;
		while (s > .80f && Fits(s) > w)
			s -= .02f;
		// what is left over is shared, but the columns do not run too far apart
		float need = Fits(s), add = Math.Clamp((w - need) / 3, 0, 14), x = left;
		for (int i = 0; i < 3; i++)
		{
			float c = Col(l, i, s) + add;
			at[i] = x + c / 2;
			x += c;
		}
		row = l.Any(q => q.Npc > 0) ? 35 : 22.5f;
		W = w;
		foreach (var (sign, text, coins) in notes ?? Array.Empty<(string, string, int)>())
			more.Add((sign, Fit(text, w - (sign == null ? 0 : 26), MS), coins));
		H = Top + l.Count * row + 4 + more.Sum(q => Math.Max(q.sign == null ? 0 : 20, q.text.Count * ML) + 3);
		Tilt = Lean(seed, .010f);
	}

	public override void Draw(float x, float y)
	{
		for (int i = 0; i < columns; i++)
		{
			Book.Stat(signs[i], x + at[i], y + 10, 20);
			if (Book.Hover == 0 && Book.In(x + at[i] - 14, y, 28, 22))
				Book.HoverText = FargoGuide.T(i == 0 ? "Life" : i == 1 ? "Armor" : "Touch");
		}
		float ty = y + Top;
		foreach (var q in l)
		{
			float mid = ty + row / 2 - 11;
			if (q.Now && l.Count > 1)
				Book.Blot(x - 4, ty - 3, W + 6, row + 4, seed, .40f);
			float nx = x;
			if (q.Npc > 0)
			{
				Book.Limb(q.Npc, x, ty + 1, 34, row - 3);
				nx += 42;
			}
			if (q.Name != null)
				Book.Text(q.Name, nx, mid, NS, q.Now ? Book.Accent : Book.Ink);
			var c = cells[l.IndexOf(q)];
			for (int i = 0; i < columns; i++)
				Book.Text(c[i], x + at[i] - Book.Width(c[i], s) / 2, mid - 1, s, q.Now || l.Count == 1 ? Book.Red : Book.Ink);
			ty += row;
			if (q != l[^1])
				Book.Line(new[] { new Vector2(x, ty - 1.5f), new Vector2(x + W * .5f, ty - 1), new Vector2(x + W - 4, ty - 2) }, Book.Ink * .22f, 1, seed + (int)ty, .4f);
		}
		ty += 4;
		foreach (var (sign, text, coins) in more)
		{
			float dx = sign == null ? 0 : 26;
			if (sign != null)
				Book.Stat(sign, x + 10, ty + 9, 20);
			if (coins > 0)
				Book.Coins(coins, x + dx, ty, .88f, Book.Accent);
			Text(text, x + dx, ty, MS, ML, Book.Ink);
			ty += Math.Max(sign == null ? 0 : 20, text.Count * ML) + 3;
		}
	}
}

/// <summary>Remarks with a small picture before each: a sign of the bestiary, the icon of a chapter or a thing.</summary>
internal class Omens : Block
{
	internal class Omen
	{
		public string Text, Chapter, Stat;
		public Point? Sign;
		public int Item, Page;
		public bool Eternity;
	}
	private readonly List<(Omen o, List<string> text)> l;
	private readonly int seed;
	private const float S = .88f, L = 20.6f, Box = 30;
	public override IEnumerable<int> Things => l.Where(q => q.o.Item > 0).Select(q => q.o.Item);
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public Omens(IEnumerable<Omen> all, int seed, float w)
	{
		this.seed = seed;
		W = w;
		l = all.Select(o => (o, Fit(o.Text, w - Box - 7, S))).ToList();
		H = l.Sum(q => High(q.text)) - 4;
		Tilt = Lean(seed, .010f);
	}
	private static float High(List<string> t) => Math.Max(Box, t.Count * L) + 5;
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
		{
			var (o, text) = l[i];
			int chapter = o.Chapter == null ? -1 : GuideData.Chapters.FindIndex(c => c.k == o.Chapter);
			bool link = o.Page != 0 || chapter >= 0 && Progress.Unlocked(chapter), on = link && Book.Hover == 0 && Book.In(x, y, W, High(text) - 5);
			float cx = x + Box / 2 - 1, cy = y + Box / 2 - 2;
			if (o.Sign is { } sign)
				Book.Sign(sign, cx, cy, 28);
			else if (o.Chapter != null)
				Book.Symbol(o.Chapter, cx, cy, 29);
			else if (o.Item > 0)
				Book.Thing(o.Item, x - 1, y - 2, Box, Box, tick: false, max: 1.5f);
			else
				Book.Line(new[] { new Vector2(x + 6, y + 10), new Vector2(x + 11, y + 15), new Vector2(x + 21, y + 3) }, o.Eternity ? Book.Teal : Book.Accent, 2, seed + i, .5f);
			float ty = y + Math.Max(0, (Box - text.Count * L) / 2 - 1);
			Text(text, x + Box + 7, ty, S, L, on ? Book.Red : o.Eternity ? Book.Teal : link ? Book.Accent : Book.Ink);
			if (link)
				Book.Under(x + Box + 7, ty + text.Count * L - 2, Book.Width(text[^1], S), (on ? Book.Red : Book.Accent) * (on ? 1 : .6f), on ? 1.9f : 1.1f, seed + i);
			if (on && o.Page != 0)
				Book.Lead(o.Page);
			else if (on)
				Book.LeadTo(chapter, GuideData.Chapters[chapter].Name);
			y += High(text);
		}
	}
}

/// <summary>Effects that do nothing to a creature, as their icons. A click opens the page of the effect.</summary>
internal class Wards : Block
{
	private readonly List<int> l;
	private readonly int per, seed;
	private const float Box = 32, Step = 40;
	public Wards(List<int> l, float w, int seed)
	{
		this.l = l;
		this.seed = seed;
		int most = Math.Max(1, (int)((w + 8) / Step)), rows = (l.Count + most - 1) / most;
		per = (l.Count + rows - 1) / rows;
		W = per * Step - 8;
		H = rows * Step - 4;
		Tilt = Lean(seed, .012f);
	}
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
		{
			float ix = x + i % per * Step, iy = y + i / per * Step;
			bool on = Book.Hover == 0 && Book.In(ix - 2, iy - 2, Box + 4, Box + 4);
			if (TextureAssets.Buff[l[i]] is { } t)
				Book.Pixels(Measure.Ready(t), null, ix + Box / 2, iy + Box / 2, Box, Box, 99, null, true);
			// struck out: it does not work
			int n = i;
			var pen = on ? Book.Red : Book.Ink;
			Book.Frame(ix - 2, iy - 2, Box + 4, Box + 4, pen * (on ? 1 : .55f), on ? 1.9f : 1.2f, seed + n);
			if (on)
				Book.Lead(Lore.Buff(l[i]), Lang.GetBuffName(l[i]) is { Length: > 0 } name ? char.ToUpper(name[0]) + name[1..] : null);
		}
	}
}

/// <summary>One colour of a slime: how it looks, how strong it is and where it is met.</summary>
internal class Shade : Block
{
	private readonly int id, seed;
	private readonly string name;
	private readonly List<string> text;
	private readonly string[] nums;
	private readonly List<int> gift;
	private const float Box = 46, S = .80f, L = 18.2f;
	public Shade(int id, List<int> gift, int seed, float w)
	{
		this.id = id;
		this.seed = seed;
		this.gift = gift;
		W = w;
		name = Lang.GetNPCNameValue(id);
		var s = Tally.Here(id);
		nums = new[] { Tally.Num(s.Life), Tally.Num(s.Armor), Tally.Num(s.Damage) };
		text = Fit(Fauna.Kin(id), w - Box - 10, S);
		H = Math.Max(Box, 41 + text.Count * L) + 3;
		Tilt = Lean(seed, .014f);
	}
	public override void Draw(float x, float y)
	{
		// the small ones stay small beside the others
		float k = MathHelper.Clamp(.62f + ContentSamples.NpcsByNetId[id].scale * .32f, .66f, 1), z = Box * k;
		Book.Blot(x - 5, y - 4, Box + 10, Box + 8, seed, .24f);
		Book.Tinted(id, x + (Box - z) / 2, y + Box - z - 2, z, z);
		float tx = x + Box + 10;
		Book.Text(name, tx, y - 2, Math.Min(.92f, .92f * (W - Box - 10) / Math.Max(1, Book.Width(name, .92f))), Book.Accent);
		float at = tx;
		for (int i = 0; i < 3; i++)
		{
			Book.Stat(i == 0 ? "HP" : i == 1 ? "Defense" : "Attack", at + 7, y + 29, 14);
			Book.Text(nums[i], at + 17, y + 20, .82f, Book.Ink);
			at += 17 + Book.Width(nums[i], .82f) + 9;
		}
		for (int i = 0; i < gift.Count; i++)
			Book.Thing(gift[i], at + i * 22, y + 18, 20, 20, tick: false, max: 1);
		Text(text, tx, y + 41, S, L, Book.Faded);
	}
}

/// <summary>Other looks of a creature with the same name, side by side on one strip of ground.</summary>
internal class Looks : Block
{
	private readonly List<int> l;
	private readonly int per, seed;
	private const float Box = 48, Step = 56, High = 60;
	public override IEnumerable<int> Things => l.Select(n => -n);
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public Looks(List<int> l, float w, int seed)
	{
		this.l = l;
		this.seed = seed;
		int most = Math.Max(1, (int)((w + 8) / Step)), rows = (l.Count + most - 1) / most;
		per = (l.Count + rows - 1) / rows;
		W = per * Step - 8;
		H = rows * High;
	}
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
			Book.Mob(l[i], x + i % per * Step, y + i / per * High, Box, Box, flip: (i + seed) % 2 == 0);
		for (int r = 0; r * per < l.Count; r++)
			Book.Line(new[] { new Vector2(x - 3, y + r * High + Box + 4), new Vector2(x + W * .5f, y + r * High + Box + 5), new Vector2(x + Math.Min(l.Count - r * per, per) * Step - 5, y + r * High + Box + 3.5f) }, Book.Ink * .6f, 1.3f, seed + r, .6f);
	}
}

/// <summary>How a critter is caught: the net, an arrow, the thing it becomes, and its golden sister.</summary>
internal class Netted : Block
{
	private readonly int npc, net, item, gold, seed;
	private readonly List<string> text, more;
	private const float Box = 50, S = .88f, L = 20.4f;
	public override IEnumerable<int> Things => new[] { item, -gold };
	public Netted(int npc, int item, int gold, string words, string golden, int seed, float w)
	{
		this.npc = npc;
		this.item = item;
		this.gold = gold;
		this.seed = seed;
		net = ItemID.Sets.IsLavaBait[item] ? ItemID.FireproofBugNet : ItemID.BugNet;
		W = w;
		text = Fit(words, w, S);
		more = Fit(golden, w - (gold > 0 ? Box + 8 : 0), S);
		H = Box + 8 + text.Count * L + (more.Count > 0 ? 6 + Math.Max(gold > 0 ? Box : 0, more.Count * L) : 0) + 3;
		Tilt = Lean(seed, .012f);
	}
	public override void Draw(float x, float y)
	{
		float x0 = x + Math.Max(0, (W - 168) / 2 - 6);
		Book.Thing(net, x0, y, Box - 4, Box - 4, tick: false, max: 2);
		Book.Arrow(x0 + Box + 2, y + 30, x0 + Box + 58, y + 26, -.25f, Book.Accent, 1.9f, seed);
		Book.Blot(x0 + Box + 62, y - 4, Box + 10, Box + 8, seed, .34f);
		Book.Thing(item, x0 + Box + 66, y, Box, Box, tick: false, max: 3);
		y += Box + 8;
		Text(text, x, y, S, L, Book.Ink);
		y += text.Count * L + 6;
		if (more.Count == 0)
			return;
		if (gold > 0)
			Book.Mob(gold, x, y, Box, Box);
		Text(more, x + (gold > 0 ? Box + 8 : 0), y + Math.Max(0, ((gold > 0 ? Box : 0) - more.Count * L) / 2), S, L, Book.Ink);
	}
}

/// <summary>Whom a resident loves and whom he can not stand, with faces and views of the places.</summary>
internal class Tastes : Block
{
	internal record Cell(int Npc, string Place, string View, List<string> Name);
	private readonly List<(AffectionLevel level, string word, string price, List<Cell> cells, float y, float h)> l = new();
	private readonly int per, seed;
	private const float Left = 88, Step = 84, Pic = 46, S = .80f, L = 17.4f;
	public override IEnumerable<int> Things => l.SelectMany(q => q.cells).Where(c => c.Npc > 0).Select(c => -c.Npc);
	public Tastes(List<(AffectionLevel level, List<(int npc, string place, string view)> who)> all, float w, int seed)
	{
		this.seed = seed;
		W = w;
		per = Math.Max(1, (int)((w - Left + 4) / Step));
		float y = 0;
		foreach (var (level, who) in all)
		{
			float k = NPCHappiness.AffectionLevelToPriceMultiplier.TryGetValue(level, out float v) ? v : 1;
			int pct = (int)MathF.Round((k - 1) * 100);
			var cells = who.Select(q => new Cell(q.npc, q.place, q.view, Fit(q.npc > 0 ? Lang.GetNPCNameValue(q.npc) : q.place, Step - 4, S))).ToList();
			float h = 0;
			for (int i = 0; i < cells.Count; i += per)
				h += Pic + 3 + cells.Skip(i).Take(per).Max(c => c.Name.Count) * L + 7;
			l.Add((level, FargoGuide.T("Beast2" + level), pct == 0 ? "" : FargoGuide.T("Beast2Price", (pct > 0 ? "+" : "−") + Math.Abs(pct)), cells, y, h));
			y += h + 3;
		}
		H = y - 6;
		W = Left + Math.Min(per, l.Max(q => q.cells.Count)) * Step;
	}
	public override void Draw(float x, float y)
	{
		foreach (var (level, word, price, cells, dy, h) in l)
		{
			var c = level > 0 ? Book.Green : Book.Red;
			bool strong = Math.Abs((int)level) >= 100;
			float ty = y + dy + 10, s = Math.Min(strong ? 1.06f : .94f, (strong ? 1.06f : .94f) * (Left - 8) / Math.Max(1, Book.Width(word, strong ? 1.06f : .94f)));
			Book.Text(word, x, ty, s, c);
			if (strong)
				Book.Under(x, ty + 23, Book.Width(word, s), c, 1.8f, seed + (int)level);
			Book.Text(price, x, ty + 28, .80f, Book.Faded);
			float cy = y + dy;
			for (int i = 0; i < cells.Count; i += per)
			{
				float high = 0;
				for (int n = i; n < Math.Min(cells.Count, i + per); n++)
				{
					var q = cells[n];
					float cx = x + Left + (n - i) * Step + (Step - 4) / 2;
					if (q.Npc > 0)
						Book.Mob(q.Npc, cx - 34, cy, 68, Pic, max: 2);
					else
						View(q, cx, cy);
					for (int j = 0; j < q.Name.Count; j++)
						Book.Text(q.Name[j], cx - Book.Width(q.Name[j], S) / 2, cy + Pic + 2 + j * L, S, Book.Ink);
					high = Math.Max(high, q.Name.Count);
				}
				cy += Pic + 3 + high * L + 7;
			}
			if (level != l[^1].level)
				Book.Line(new[] { new Vector2(x, y + dy + h), new Vector2(x + W * .5f, y + dy + h + 1), new Vector2(x + W, y + dy + h - .5f) }, Book.Ink * .25f, 1.1f, seed + (int)level, .5f);
		}
	}
	/// <summary>A small view of the place, glued in.</summary>
	private static void View(Cell q, float cx, float cy)
	{
		int page = q.View == null ? 0 : Wild.Page(q.View);
		bool on = page != 0 && Book.Hover == 0 && Book.In(cx - 32, cy, 64, Pic);
		if (Wild.View(q.View) is { } v)
			Book.Fill(v.t, cx - 31, cy + 2, 62, Pic - 5, v.c.R + v.c.G + v.c.B < 240 ? Color.Lerp(v.c, Color.White, .38f) : v.c);
		else if (Wild.Sign(q.View) is { } sign)
			Book.Sign(sign, cx, cy + Pic / 2, 38);
		Book.Frame(cx - 32, cy + 1, 64, Pic - 3, on ? Book.Red : Book.Ink * .75f, on ? 1.9f : 1.3f, q.Place.Length);
		if (on)
			Book.Lead(page, q.Place);
	}
}

/// <summary>Faces of neighbours, some are glad and some are not.</summary>
internal class Faces : Block
{
	private readonly List<(string word, Color c, List<(int npc, string note)> who, float y)> l = new();
	private readonly int per;
	private const float Box = 38, Step = 43, S = .88f;
	public override IEnumerable<int> Things => l.SelectMany(q => q.who).Select(q => -q.npc);
	public Faces(List<(string word, Color c, List<(int npc, string note)> who)> all, float w)
	{
		per = Math.Max(1, (int)((w + 5) / Step));
		W = w;
		foreach (var (word, c, who) in all)
		{
			l.Add((word, c, who, H));
			H += 22 + (who.Count + per - 1) / per * (Box + 6) + 5;
		}
		H -= 6;
	}
	public override void Draw(float x, float y)
	{
		foreach (var (word, c, who, dy) in l)
		{
			Book.Text(word, x, y + dy, S, c);
			for (int i = 0; i < who.Count; i++)
				Book.Mob(who[i].npc, x + i % per * Step, y + dy + 23 + i / per * (Box + 6), Box, Box, who[i].note, 2);
		}
	}
}

/// <summary>
/// Goods of a resident sorted by the condition under which they are sold: the condition in words, under it the things with their prices.
/// All things stand at equal distances.
/// </summary>
internal class Counter : Block
{
	internal class Stall
	{
		public string Title;
		public List<(Item item, string label)> Goods = new();
		/// <summary>Every thing has a condition of its own, it is written beside it.</summary>
		public bool List;
		public int Rank;
		internal float X, Y, W, H;
		internal int Cols;
		internal List<string> Head;
		internal List<(float x, float y, List<string> text)> At = new();
		/// <summary>How many lines of every text are the name of the thing.</summary>
		internal List<int> Named = new();
	}
	private readonly List<Stall> l;
	private readonly int seed;
	private const float CW = 60, CH = 64, Pic = 42, TS = .88f, TL = 20.4f, S = .80f, L = 17.6f;
	public override IEnumerable<int> Things => l.SelectMany(q => q.Goods).Select(g => g.item.type);
	public override IEnumerable<string> Topics => Array.Empty<string>();

	private Counter(List<Stall> l, float w, float h, int seed)
	{
		this.l = l;
		this.seed = seed;
		(W, H) = (w, h);
	}

	private static void Shape(Stall q, float max)
	{
		int n = q.Goods.Count, most = (int)(max / CW);
		q.At.Clear();
		q.Named.Clear();
		if (q.List)
		{
			q.W = max;
			q.Cols = max > 330 ? 2 : 1;
			q.Head = Fit(q.Title, max - 8, TS);
			float cw = (max - (q.Cols - 1) * 12) / q.Cols, y = q.Head.Count * TL + 8;
			for (int i = 0; i < n; i += q.Cols)
			{
				float high = 0;
				for (int c = 0; c < q.Cols && i + c < n; c++)
				{
					// a name of the thing before the condition is written in lines of its own
					string[] said = q.Goods[i + c].label.Split('|');
					var text = said.SelectMany(t => Fit(t, cw - Pic - 10, S)).ToList();
					q.Named.Add(said.Length > 1 ? Fit(said[0], cw - Pic - 10, S).Count : 0);
					q.At.Add((c * (cw + 12), y, text));
					high = Math.Max(high, Math.Max(Pic + 4, 18 + text.Count * L));
				}
				y += high + 7;
			}
			q.H = y - 3;
			return;
		}
		// a last row with a single thing looks lost, the rows are made equal
		int rows = (n + most - 1) / most;
		q.Cols = (n + rows - 1) / rows;
		q.W = Math.Max(q.Cols * CW, Math.Min(Book.Width(q.Title, TS) + 6, Math.Max(q.Cols * CW, 134)));
		q.Head = Fit(q.Title, q.W, TS);
		for (int i = 0; i < n; i++)
			q.At.Add((i % q.Cols * CW, q.Head.Count * TL + 7 + i / q.Cols * CH, null));
		q.H = q.Head.Count * TL + 7 + rows * CH;
	}

	/// <summary>Divides the goods into blocks that fit on a page: the first of them is low, so that it finds a place under something else.</summary>
	public static List<(Func<float, Block> make, string title)> Cut(List<Stall> all, float w, float first, float high, int seed)
	{
		var rest = new List<Stall>();
		foreach (var q in all)
		{
			if (q.List)
			{
				rest.Add(q);
				continue;
			}
			// very many things go on in the next block
			for (int i = 0; i < q.Goods.Count;)
			{
				int part = Math.Min(q.Goods.Count - i, (int)(w / CW) * 6);
				Stall s;
				do
				{
					s = new Stall { Title = q.Title, Rank = q.Rank, Goods = q.Goods.Skip(i).Take(part).ToList() };
					Shape(s, w);
				}
				while (s.H > high && --part > 0);
				rest.Add(s);
				i += s.Goods.Count;
			}
		}
		var res = new List<(Func<float, Block>, string)>();
		var block = new List<Stall>();
		var named = new HashSet<string>();
		float y = 0;
		void Close()
		{
			if (block.Count == 0)
				return;
			var (l, h, s) = (block, y - 10, seed + res.Count);
			// a list that stands alone needs only one title; where every thing has its own name and condition, the title is not written again
			bool list = res.Count > 0 && l.Count == 1 && l[0].List;
			string title = list && !(named.Contains(l[0].Title) && l[0].Goods.All(g => g.label.Contains('|'))) ? l[0].Title : null;
			foreach (var q in l.Where(q => q.List))
				named.Add(q.Title);
			if (list)
			{
				l[0].Title = "";
				Shape(l[0], w);
				h = l[0].H;
			}
			res.Add((_ => new Counter(l, w, h, s), title));
			block = new();
			y = 0;
		}
		while (rest.Count > 0)
		{
			if (rest[0].List)
			{
				// as much of the list as fits here, the rest goes on in the next block
				var q = rest[0];
				float free = (res.Count == 0 ? first : high) - y;
				Stall s;
				int part = q.Goods.Count + 1;
				do
				{
					part--;
					s = new Stall { Title = q.Title, List = true, Rank = q.Rank, Goods = q.Goods.Take(part).ToList() };
					Shape(s, w);
				}
				while (s.H > free && part > 1);
				if (y > 0 && (s.H > free || part < Math.Min(6, q.Goods.Count)))
				{
					Close();
					continue;
				}
				// two of them stand in a line
				if (part < q.Goods.Count && part % 2 == 1 && part > 1)
				{
					s.Goods.RemoveAt(part - 1);
					Shape(s, w);
				}
				q.Goods = q.Goods.Skip(s.Goods.Count).ToList();
				if (q.Goods.Count == 0)
					rest.RemoveAt(0);
				(s.X, s.Y) = (0, y);
				block.Add(s);
				y += s.H + 10;
				continue;
			}
			var row = new List<Stall> { rest[0] };
			rest.RemoveAt(0);
			float x = row[0].W, tall = row[0].H;
			// what follows may stand beside it if it is not much taller
			for (int i = 0; i < rest.Count; i++)
				if (!rest[i].List && x + 14 + rest[i].W <= w && rest[i].H <= tall + 62 && rest[i].H >= tall - CH - 20)
				{
					x += 14 + rest[i].W;
					tall = Math.Max(tall, rest[i].H);
					row.Add(rest[i]);
					rest.RemoveAt(i--);
				}
			if (y > 0 && y + tall > (res.Count == 0 ? first : high))
				Close();
			float at = 0, gap = row.Count > 1 ? Math.Min(26, (w - row.Sum(q => q.W)) / (row.Count - 1)) : 0;
			foreach (var q in row)
			{
				(q.X, q.Y) = (at, y);
				at += q.W + gap;
				block.Add(q);
			}
			y += tall + 10;
		}
		Close();
		return res;
	}

	public override void Draw(float x, float y)
	{
		for (int n = 0; n < l.Count; n++)
		{
			var q = l[n];
			float ox = x + q.X, oy = y + q.Y;
			for (int i = 0; i < q.Head.Count; i++)
				Book.Text(q.Head[i], ox, oy + i * TL, TS, Book.Accent);
			if (q.Head.Count > 0)
				Book.Under(ox, oy + q.Head.Count * TL, Math.Min(q.W, q.Head.Max(h => Book.Width(h, TS))), Book.Accent * .7f, 1.3f, seed + n);
			for (int i = 0; i < q.Goods.Count; i++)
			{
				var (item, _) = q.Goods[i];
				var (dx, dy, text) = q.At[i];
				Price(item, out int coins, out int medal, out int many);
				float px = ox + dx, py = oy + dy;
				Book.Thing(item.type, px + (q.List ? 0 : (CW - Pic) / 2 - 2), py, Pic, Pic, max: 2);
				float pw = medal > 0 ? Book.Width(many.ToString(), S) + 17 : Book.Sum(coins, S), at = q.List ? px + Pic + 10 : px + (CW - 4 - pw) / 2, top = q.List ? py - 1 : py + Pic + 1;
				if (medal > 0)
				{
					Book.Text(many.ToString(), at, top, S, Book.Ink);
					Book.Thing(medal, at + pw - 16, top + 1, 16, 16, tick: false, max: 1);
				}
				else
					Book.Coins(coins, at, top, S, Book.Ink);
				for (int j = 0; text != null && j < text.Count; j++)
					Book.Text(text[j], px + Pic + 10, py + 17 + j * L, S, j < q.Named[i] ? Book.Ink : Book.Faded);
			}
		}
	}

	private static readonly Dictionary<int, int> money = new();
	/// <summary>Price of a thing in coins, or in the special money of the shop.</summary>
	private static void Price(Item i, out int coins, out int medal, out int many)
	{
		(coins, medal, many) = (i.shopCustomPrice ?? i.value, 0, 0);
		if (i.shopSpecialCurrency < 0)
			return;
		if (!money.TryGetValue(i.shopSpecialCurrency, out medal))
			try
			{
				if (Terraria.GameContent.UI.CustomCurrencyManager.TryGetCurrencySystem(i.shopSpecialCurrency, out var sys) && typeof(Terraria.GameContent.UI.CustomCurrencySystem).GetField("_valuePerUnit", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(sys) is Dictionary<int, int> units && units.Count > 0)
					medal = units.OrderBy(q => q.Value).First().Key;
				money[i.shopSpecialCurrency] = medal;
			}
			catch { money[i.shopSpecialCurrency] = 0; }
		if (medal > 0)
			many = coins;
	}
}

internal static partial class Pages
{
	private static Tally.Set Same(Tally.Set s) => s with { Coins = 0, Push = 0 };

	/// <summary>Strength in every difficulty, coins and how far it flies from a hit.</summary>
	private static void Might(int npc, NPC s)
	{
		var modes = new List<(int hard, string name)> { (Tally.Classic, "Beast2Classic"), (Tally.Expert, "Beast2Expert"), (Tally.Master, "Beast2Master") };
		// Eternity is worth a line only where it changes the creature
		var hard = Tally.Of(npc, Main.GameMode == 2 ? Tally.Master : Tally.Expert);
		if (Tally.HasEternity && Same(Tally.Of(npc, Tally.Eternity)) != Same(hard))
			modes.Add((Tally.Eternity, "Beast2Eternity"));
		int now = Tally.Now == Tally.Eternity && modes.Count < 4 ? Main.GameMode : Tally.Now;
		var lines = modes.Select(m => new Strength.Line(FargoGuide.T(m.name), Tally.Of(npc, m.hard), m.hard == now)).ToList();
		// townsfolk and critters are the same everywhere
		if (lines.All(q => Same(q.S) == Same(lines[0].S)))
			lines = new() { new Strength.Line(null, lines[0].S) };
		var here = Tally.Here(npc);
		var notes = new List<(string, string, int)>();
		bool foe = !s.townNPC && !s.friendly && s.lifeMax > 1;
		if (here.Coins > 0 && foe)
			notes.Add(("Gold", null, here.Coins));
		if (foe)
			notes.Add(("Knockback", FargoGuide.T(here.Push <= 0 ? "Beast2Push0" : here.Push <= .4f ? "Beast2Push1" : here.Push <= .8f ? "Beast2Push2" : "Beast2Push3"), 0));
		// the same creature may be larger or smaller, that changes its strength
		var sizes = Sizes(npc).Select(Tally.Here).Append(here).ToList();
		if (sizes.Count > 1)
			notes.Add((null, FargoGuide.T("Beast2Sizes", Tally.Num(sizes.Min(q => q.Life)), Tally.Num(sizes.Max(q => q.Life)), sizes.Min(q => q.Damage), sizes.Max(q => q.Damage)), 0));
		float need = Strength.Need(lines);
		int seed = npc % 1000;
		if (lines.Count == 1)
			Head("Numbers", w => new Strength(lines, w, seed, notes), 150, 170);
		else
			Head("Numbers", w => new Strength(lines, w, seed, notes), need <= 178 ? new[] { 178f, 188 } : new[] { need, need + 14 });
	}

	private static readonly Dictionary<int, List<int>> sizesOf = new();
	/// <summary>Larger and smaller ones of the same creature.</summary>
	private static List<int> Sizes(int npc)
	{
		if (sizesOf.Count == 0)
			for (int n = -65; n < -10; n++)
				if (ContentSamples.NpcsByNetId.TryGetValue(n, out var s))
					(sizesOf.TryGetValue(s.type, out var l) ? l : sizesOf[s.type] = new()).Add(n);
		return sizesOf.TryGetValue(npc, out var q) ? q : new();
	}

	private static HashSet<string> eventNames;
	private static string eventsBuilt;
	/// <summary>A Blood Moon is not a place, it is a time.</summary>
	private static bool IsEvent(string place)
	{
		if (eventNames == null || eventsBuilt != Language.ActiveCulture.Name)
		{
			eventsBuilt = Language.ActiveCulture.Name;
			eventNames = new[] { "Events.SlimeRain", "Events.BloodMoon", "Events.Halloween", "Events.Christmas", "Events.Eclipse", "Events.Party", "Invasions.Goblins", "Invasions.Pirates", "Invasions.Martian", "Invasions.OldOnesArmy", "Invasions.PumpkinMoon", "Invasions.FrostMoon", "Invasions.FrostLegion" }.Select(k => Wild.Called(k) ?? Language.GetTextValue("Bestiary_" + k)).ToHashSet();
		}
		return eventNames.Contains(place);
	}

	/// <summary>Where it lives, from when on it comes and how often.</summary>
	/// <param name="scene">Place that is written under the photo: it is not said twice.</param>
	private static void Home(int npc, NPC s, List<string> here, string scene)
	{
		// the bestiary shows a resident in the place he likes, that is told in another list
		var places = s.townNPC && npc != NPCID.OldMan ? new() : here.Where(p => !IsEvent(p)).ToList();
		if (places.Count == 1 && places[0] == scene)
			places.Clear();
		var omens = new List<Omens.Omen>();
		foreach (string p in here.Where(p => IsEvent(p) && p != scene))
			omens.Add(new() { Text = FargoGuide.T("Beast2Event", p), Sign = Wild.Sign(p), Page = Wild.Page(p) });
		if (Fauna.Boss(npc) is { } boss)
			omens.Add(new() { Text = FargoGuide.T("Beast2With"), Chapter = boss });
		if (Fauna.Stage(npc) is { } st)
			omens.Add(new() { Text = FargoGuide.T("Beast2From_" + st), Chapter = st switch { "mech" => "destroyer", "mechs" => "prime", _ => st } });
		var times = Wild.When(npc);
		string say = Fauna.Say(npc);
		var hour = times.Select(Wild.Sign).FirstOrDefault(q => q != null);
		bool told = times.Count > 0 && Tells(say, times);
		if (times.Count > 0 && !told)
			omens.Add(new() { Text = Capital(string.Join(", ", times.Select(Moment))) + ".", Sign = hour });
		if (Fauna.Wave(npc) is > 0 and var wave)
			omens.Add(new() { Text = FargoGuide.T(wave == 1 ? "Beast2Wave1" : "Beast2Wave", wave) });
		if (say != null)
			omens.Add(new() { Text = say, Sign = told ? hour : null });
		if (Fauna.Early(npc) is { } early)
			omens.Add(new() { Text = early, Eternity = true });
		if (s.rarity > 0 && s.catchItem <= 0 && !s.townNPC)
			omens.Add(new() { Text = FargoGuide.T("Beast2Rare"), Item = ItemID.LifeformAnalyzer });
		int seed = rng.Next(1000);
		bool join = places.Count > 0 && omens.Count is > 0 and < 3;
		if (places.Count > 0)
			Head("Lives", w => new Pile(places.Select((p, i) => (Block)new Way(p, Wild.Page(p), 0, seed + i, w)).Concat(join ? new Block[] { new Omens(omens, seed, w) } : Array.Empty<Block>()), 6), 172, 196, 230);
		if (!join && omens.Count > 0)
			Head("Beast2When", w => new Omens(omens, seed, w), 176, 206, 236, 270);
	}

	private static string Capital(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
	private static string Moment(string time)
	{
		foreach (var (key, own) in new[] { ("Bestiary_Times.DayTime", "Day"), ("Bestiary_Times.NightTime", "Night"), ("Bestiary_Events.Rain", "Rain"), ("Bestiary_Events.WindyDay", "Wind"), ("Bestiary_Events.Sandstorm", "Sand"), ("Bestiary_Events.Blizzard", "Snow") })
			if (Language.GetTextValue(key) == time)
				return FargoGuide.T("Beast2At" + own);
		return time.ToLower();
	}

	private static List<int> harms;
	/// <summary>Effects a player can put on a creature. Those of other mods are found by themselves: they do something to creatures.</summary>
	private static List<int> Harms()
	{
		if (harms != null)
			return harms;
		var l = new List<int> { BuffID.Poisoned, BuffID.OnFire, BuffID.OnFire3, BuffID.Frostburn, BuffID.Frostburn2, BuffID.Venom, BuffID.CursedInferno, BuffID.Ichor, BuffID.ShadowFlame, BuffID.Confused, BuffID.BetsysCurse, BuffID.Daybreak, BuffID.Midas, BuffID.Oiled, BuffID.DryadsWardDebuff };
		for (int b = BuffID.Count; b < BuffLoader.BuffCount; b++)
			try
			{
				if (Main.debuff[b] && !BuffID.Sets.IsATagBuff[b] && BuffLoader.GetBuff(b) is { } m && m.GetType().GetMethod("Update", new[] { typeof(NPC), typeof(int).MakeByRefType() })?.DeclaringType != typeof(ModBuff))
					l.Add(b);
			}
			catch { }
		return harms = l;
	}

	/// <summary>What does nothing to it: worth knowing before the fight.</summary>
	private static void Proof(int npc, NPC s)
	{
		if (s.townNPC || s.friendly || s.lifeMax <= 1)
			return;
		int seed = npc % 97;
		var safe = Harms().Where(b => s.buffImmune[b]).DistinctBy(Lang.GetBuffName).ToList();
		if (NPCID.Sets.ImmuneToAllBuffs[npc] || NPCID.Sets.ImmuneToRegularBuffs[npc] || safe.Count(b => b < BuffID.Count) > 12)
			Head("Immune", w => new TextBlock(FargoGuide.T(NPCID.Sets.ImmuneToAllBuffs[npc] ? "Beast2ProofAll" : "Beast2Proof"), .90f, Book.Ink, w), 196, 230, 280);
		else if (safe.Count is > 0 and < 4)
			Head("Immune", w => new Pile(safe.Select((b, i) => (Block)new BuffWay(b, null, seed + i, w)), 3), 172, 206, 236);
		else if (safe.Count > 0)
			Head("Immune", w => new Wards(safe.Take(24).ToList(), w, seed), safe.Count < 5 ? new[] { 168f, 196 } : new[] { 196f, 236, 280, 330 });
	}

	/// <summary>Things only this colour drops: they are the reason to hunt it.</summary>
	private static List<int> Gifts(int id, int type)
	{
		var usual = Progress.Loot(type).Select(d => d.Type).ToHashSet();
		return Progress.Loot(id).Where(d => !usual.Contains(d.Type) && d.Rate > .02f).Select(d => d.Type).Take(2).ToList();
	}

	static partial void BeastFacts(int npc)
	{
		var s = ContentSamples.NpcsByNetId[npc];
		string name = Lang.GetNPCNameValue(npc);
		// a resident: how to get him into the house comes before everything else
		if (Fauna.Town(npc) is { } t)
		{
			int seed = note++;
			var l = new List<Omens.Omen>();
			if (t.Come.Length > 0)
				l.Add(new() { Text = t.Come, Item = t.Item });
			if (t.House)
				l.Add(new() { Text = FargoGuide.T(NPCID.Sets.IsTownPet[npc] || NPCID.Sets.IsTownSlime[npc] ? "Beast2Home" : "Beast2House"), Item = ItemID.WoodenDoor });
			// Mutant's Mod lets the net catch residents too
			if (s.townNPC && s.catchItem > 0 && Main.npcCatchable[npc])
				l.Add(new() { Text = FargoGuide.T("Beast2Carry"), Item = ItemID.BugNet });
			Head("Beast2Come", w => new Omens(l, seed, w), 176, 206, 240, 280);
			if (t.Use != null)
				Head("Beast2Use", w => new TextBlock(t.Use, .90f, Book.Ink, w), 196, 230, 280);
		}
		// other colours of a slime
		var kin = Enumerable.Range(1, 10).Select(i => -i).Where(i => ContentSamples.NpcsByNetId.TryGetValue(i, out var k) && k.type == npc && Fauna.Kin(i) != null).OrderBy(i => i switch { -3 => 0, -7 => 1, -8 => 2, -9 => 3, -6 => 4, -10 => 5, -5 => 6, _ => 7 }).ToList();
		if (kin.Count > 0)
		{
			int seed = note;
			note += kin.Count;
			Head("Beast2Kin", w => new Grid(kin.Select((id, i) => (Func<float, Block>)(q => new Shade(id, Gifts(id, npc), seed + i, q))), w), kin.Count > 2 ? new[] { 424f } : new[] { 200f, 220 });
		}
		// creatures that differ only in clothes have the same name
		var looks = Alikes(npc);
		if (looks.Count > 0)
		{
			int seed = note++;
			Head("Beast2Looks", w => new Looks(looks.Take(14).ToList(), w, seed), looks.Count < 5 ? new[] { 168f, 216, 272 } : new[] { 272f, 330, 384 });
		}
		// grades of the Old One's Army
		if (Fauna.Tiers(npc) is { Length: > 1 } tiers)
		{
			int hard = Tally.Now < 0 ? Tally.Classic : Tally.Now, seed = note++;
			var lines = tiers.Select(n => new Strength.Line(FargoGuide.T("Beast2Tier" + Fauna.Grade(n)), Tally.Of(n, hard))).ToList();
			float need = Strength.Need(lines);
			Head("Beast2Tiers", w => new Strength(lines, w, seed), need, need + 20);
		}
		Limbs(npc);
		if (s.catchItem > 0 && !s.townNPC && NPCID.Sets.CountsAsCritter[npc])
			Catch(npc, s);
	}

	/// <summary>Parts of a boss that have life of their own.</summary>
	/// <param name="brief">The numbers of the boss itself stand right above and are not told again.</param>
	internal static void Limbs(int npc, bool brief = false)
	{
		if (Fauna.Limbs(npc) is not { Count: > 0 } parts)
			return;
		if (brief && npc is not (NPCID.EaterofWorldsHead or NPCID.MoonLordCore))
			parts = parts.Where(p => p.Npc != npc).ToList();
		if (parts.Count == 0)
			return;
		// a part that stands in the table gets no note of its own with the same numbers
		if (brief)
			mobs.RemoveAll(m => parts.Any(p => p.Npc == m));
		int hard = Tally.Now < 0 ? Tally.Classic : Tally.Now, seed = note++;
		var lines = parts.Select(p =>
		{
			int count = p.Count > 0 ? p.Count : p.Npc == NPCID.Creeper ? NPC.GetBrainOfCthuluCreepersCount() : NPC.GetEaterOfWorldsSegmentsCount();
			return new Strength.Line(p.Name + (count > 1 ? " ×" + count : ""), Tally.Of(p.Npc, hard), false, p.Npc);
		}).ToList();
		float need = Strength.Need(lines);
		Head("Beast2Parts", w => new Strength(lines, w, seed), need, need + 24);
	}

	private static readonly Dictionary<string, List<int>> sameName = new();
	private static string sameBuilt;
	/// <summary>Other creatures of the bestiary with the same name.</summary>
	private static List<int> Alikes(int npc)
	{
		if (sameBuilt != Language.ActiveCulture.Name)
		{
			sameBuilt = Language.ActiveCulture.Name;
			sameName.Clear();
			for (int n = 1; n < NPCLoader.NPCCount; n++)
			{
				var s = ContentSamples.NpcsByNetId[n];
				if (s.boss || s.townNPC || NPCID.Sets.NPCBestiaryDrawOffset.TryGetValue(n, out var o) && o.Hide || !(Main.BestiaryDB.FindEntryByNPCID(n)?.Info?.Count > 0) || Lang.GetNPCNameValue(n) is not { Length: > 0 } name)
					continue;
				(sameName.TryGetValue(name, out var l) ? l : sameName[name] = new()).Add(n);
			}
		}
		return sameName.TryGetValue(Lang.GetNPCNameValue(npc), out var q) ? q.Where(n => n != npc && Progress.ChapterOf(n) == null).ToList() : new();
	}

	private static readonly (int gold, int[] plain)[] golden =
	{
		(NPCID.GoldBunny, new int[] { NPCID.Bunny, NPCID.BunnySlimed, NPCID.BunnyXmas, NPCID.PartyBunny }), (NPCID.GoldBird, new int[] { NPCID.Bird, NPCID.BirdBlue, NPCID.BirdRed }), (NPCID.GoldButterfly, new int[] { NPCID.Butterfly }), (NPCID.GoldFrog, new int[] { NPCID.Frog }),
		(NPCID.GoldGrasshopper, new int[] { NPCID.Grasshopper }), (NPCID.GoldMouse, new int[] { NPCID.Mouse }), (NPCID.GoldWorm, new int[] { NPCID.Worm }), (NPCID.SquirrelGold, new int[] { NPCID.Squirrel, NPCID.SquirrelRed }), (NPCID.GoldGoldfish, new int[] { NPCID.Goldfish }),
		(NPCID.GoldDragonfly, new int[] { NPCID.BlackDragonfly, NPCID.BlueDragonfly, NPCID.GreenDragonfly, NPCID.OrangeDragonfly, NPCID.RedDragonfly, NPCID.YellowDragonfly }), (NPCID.GoldLadyBug, new int[] { NPCID.LadyBug }), (NPCID.GoldWaterStrider, new int[] { NPCID.WaterStrider }), (NPCID.GoldSeahorse, new int[] { NPCID.Seahorse }),
	};

	/// <summary>A critter: with what it is caught, what it is good for and how rare the golden one is.</summary>
	private static void Catch(int npc, NPC s)
	{
		int item = s.catchItem, seed = note++;
		var i = ContentSamples.ItemsByType[item];
		string words = FargoGuide.T(ItemID.Sets.IsLavaBait[item] ? "Beast2NetLava" : "Beast2Net");
		if (i.bait > 0 && item != ItemID.TruffleWorm)
			words += " " + FargoGuide.T("Beast2Bait", i.bait);
		if (i.value >= 500)
			words += " " + FargoGuide.T("Beast2Worth", Coins(i.value / 5));
		int gold = golden.FirstOrDefault(q => q.plain.Contains(npc)).gold;
		string more = gold > 0 ? FargoGuide.T("Beast2Golden", NPC.goldCritterChance, Coins(ContentSamples.ItemsByType[ContentSamples.NpcsByNetId[gold].catchItem].value / 5)) : golden.Any(q => q.gold == npc) ? FargoGuide.T("Beast2IsGolden", NPC.goldCritterChance) : null;
		Head("Beast2Catch", w => new Netted(npc, item, gold, words, more, seed, w), 200, 230, 264);
		var use = GuideData.AllUses(item).Take(24).ToList();
		if (use.Count > 0)
			Heap(use.Select(q => (new[] { q }, (string)null)).ToList(), 46, "Beast2Made");
	}

	// ---------- residents ----------
	private static FieldInfo moods;
	private static bool Mood(int npc, out PersonalityProfile p)
	{
		p = null;
		moods ??= typeof(ShopHelper).GetField("_database", BindingFlags.Instance | BindingFlags.NonPublic);
		return moods?.GetValue(Main.ShopHelper) is PersonalityDatabase db && db.TryGetProfileByNPCID(npc, out p) && p != null;
	}

	/// <summary>The place of the bestiary that shows a biome of the residents.</summary>
	private static string Scene(string key) => key switch
	{
		"Forest" => Wild.Called("Surface"), "NormalUnderground" => Wild.Called("Underground"), "Snow" => Wild.Called("Snow"), "Desert" => Wild.Called("Desert"), "Jungle" => Wild.Called("Jungle"), "Ocean" => Wild.Called("Ocean"),
		"Hallow" => Wild.Called("TheHallow"), "Mushroom" => Wild.Called("SurfaceMushroom"), "Dungeon" => Wild.Called("TheDungeon"), "Corruption" => Wild.Called("TheCorruption"), "Crimson" => Wild.Called("Crimson"),
		_ when key.EndsWith(".Sky") => Wild.Called("Sky"), _ => null,
	};

	private static readonly AffectionLevel[] levels = { AffectionLevel.Love, AffectionLevel.Like, AffectionLevel.Dislike, AffectionLevel.Hate };

	static partial void BeastTown(int npc)
	{
		int seed = npc % 311;
		var love = levels.ToDictionary(k => k, _ => new List<(int npc, string place, string view)>());
		try
		{
			if (Mood(npc, out var p))
				foreach (var trait in p.ShopModifiers)
					if (trait is BiomePreferenceListTrait biomes)
						foreach (var b in biomes.Preferences.Where(b => love.ContainsKey(b.Affection)))
							love[b.Affection].Insert(0, (0, Capital(Regex.Replace(ShopHelper.BiomeNameByKey(b.Biome.NameKey), "^[Tt]he ", "")), Scene(b.Biome.NameKey)));
					else if (trait is NPCPreferenceTrait who && love.ContainsKey(who.Level) && Wild.Has(who.NpcId))
						love[who.Level].Add((who.NpcId, null, null));
		}
		catch (Exception e) { ModContent.GetInstance<FargoGuide>().Logger.Warn("Moods of " + npc + ": " + e.Message); }
		// everybody likes the Princess, the game does not keep that in the same table
		if (npc != NPCID.Princess && levels.Any(k => love[k].Count > 0) && levels.All(k => love[k].All(q => q.npc != NPCID.Princess)))
			love[AffectionLevel.Like].Add((NPCID.Princess, null, null));
		var rows = levels.Where(k => love[k].Count > 0).Select(k => (k, love[k])).ToList();
		if (rows.Count > 0)
			Head("Beast2Likes", w => new Tastes(rows, w, seed), 424);
		else if (npc == NPCID.Princess)
			Head("Beast2Likes", w => new TextBlock(FargoGuide.T("Beast2Princess"), .90f, Book.Ink, w), 206, 240, 280);
		if (rows.Count > 0 && Neighbours(npc) is { Count: > 0 } near)
			Head("Beast2Others", w => new Faces(near, w), 214, 256, 300);
		Shop(npc, seed);
	}

	/// <summary>Who is glad to live beside him and who is not.</summary>
	private static List<(string, Color, List<(int, string)>)> Neighbours(int npc)
	{
		var glad = new List<(int, string)>();
		var sad = new List<(int, string)>();
		try
		{
			for (int n = 1; n < NPCLoader.NPCCount; n++)
				if (n != npc && ContentSamples.NpcsByNetId[n].townNPC && Mood(n, out var p) && p.ShopModifiers.OfType<NPCPreferenceTrait>().FirstOrDefault(t => t.NpcId == npc) is { } t && levels.Contains(t.Level))
					(t.Level > 0 ? glad : sad).Add((n, FargoGuide.T("Beast2" + t.Level)));
		}
		catch { }
		var res = new List<(string, Color, List<(int, string)>)>();
		if (glad.Count > 0)
			res.Add((FargoGuide.T("Beast2Glad"), Book.Green, glad));
		if (sad.Count > 0)
			res.Add((FargoGuide.T("Beast2Sad"), Book.Red, sad));
		return res;
	}

	/// <summary>Beginnings of conditions that many things of one shop share: they are written once above all of them.</summary>
	private static readonly (string starts, string ends, string title)[] shared =
	{
		("После победы над ", "", "Beast2After"), ("After defeating ", "", "Beast2After"),
		("После того, как вы подобрали ", "", "Beast2Found"), ("After having picked up ", "", "Beast2Found"),
		("Если с вами ", "", "Beast2Carried"), ("If you carry ", "", "Beast2Carried"),
		("Если в мире есть ", "", "Beast2Present"), ("If there is the ", "", "Beast2Present"),
	};

	private static int Rank(List<Condition> l)
	{
		if (l.Count == 0)
			return 0;
		string k = l[0].Description.Key;
		return k.EndsWith("InHardmode") ? 1 : k.Contains("Downed") || k.EndsWith("Down") ? 2 : k.Contains(".Time") || k.Contains("Moon") || k.Contains("Sun") || k.Contains("Eclipse") || k.Contains("Windy") || k.Contains("Party") ? 4 : k.Contains(".In") || k.Contains(".NotIn") ? 3 : k.Contains("Halloween") || k.Contains("Christmas") || k.Contains(".World") ? 6 : 5;
	}

	/// <summary>Everything a resident sells, in all of his shops.</summary>
	private static void Shop(int npc, int seed)
	{
		var pylons = new HashSet<int>();
		try
		{
			foreach (var e in NPCShopDatabase.GetPylonEntries())
				pylons.Add(e.Item.type);
		}
		catch { }
		var shops = NPCShopDatabase.AllShops.Where(q => q.NpcType == npc).ToList();
		foreach (var shop in shops)
		{
			var stalls = new List<Counter.Stall>();
			// goods of the worlds made with a secret word are shown only there
			var goods = shop.ActiveEntries.Where(e => e.Item is { IsAir: false } && !e.Conditions.Any(c => c.Description.Key is "Conditions.WorldRemix" or "Conditions.WorldAnniversary" && !c.IsMet())).ToList();
			var pylon = goods.Where(e => pylons.Contains(e.Item.type) || e.Conditions.Contains(Condition.HappyEnoughToSellPylons)).ToList();
			foreach (var g in goods.Except(pylon).Select(e => (e.Item, on: e.Conditions.ToList())).Select(e => (e.Item, e.on, text: Words(e.on))).GroupBy(e => e.text))
				stalls.Add(new Counter.Stall { Title = g.Key, Rank = Rank(g.First().on), Goods = g.DistinctBy(e => e.Item.type).Select(e => (e.Item, (string)null)).ToList() });
			// many things, each with a victory of its own: one list with the names beside the things
			foreach (var (starts, ends, title) in shared)
			{
				var same = stalls.Where(q => q.Title.StartsWith(starts) && q.Title.EndsWith(ends) && q.Goods.Count == 1).ToList();
				if (same.Count < 4)
					continue;
				int at = stalls.IndexOf(same[0]);
				stalls.RemoveAll(same.Contains);
				stalls.Insert(Math.Min(at, stalls.Count), new Counter.Stall { List = true, Title = FargoGuide.T(title), Rank = same[0].Rank, Goods = same.SelectMany(q => q.Goods.Select(g => (g.item, Capital(Regex.Replace(q.Title[starts.Length..^ends.Length], "^(a|an|the) ", ""))))).ToList() });
			}
			// lonely things stand in one list too, each with its own condition
			var lone = stalls.Where(q => !q.List && q.Goods.Count == 1 && q.Title.Length > 0).OrderBy(q => q.Rank).ToList();
			if (lone.Count > 3)
			{
				stalls.RemoveAll(lone.Contains);
				stalls.Add(new Counter.Stall { List = true, Title = FargoGuide.T("Beast2Each"), Rank = 9, Goods = lone.Select(q => (q.Goods[0].item, q.Goods[0].item.Name + "|" + q.Title)).ToList() });
			}
			stalls = stalls.OrderBy(q => q.Rank).ToList();
			foreach (var q in stalls.Where(q => q.Title.Length == 0))
				q.Title = FargoGuide.T(shop is TravellingMerchantShop ? "Beast2Sometimes" : "Beast2Always");
			// they are the same in every shop of one resident
			if (pylon.Count > 0 && shop == shops[^1])
				stalls.Add(new Counter.Stall { Title = FargoGuide.T("Beast2Pylon"), Goods = pylon.DistinctBy(e => e.Item.type).Select(e => (e.Item, (string)null)).ToList() });
			if (stalls.Count == 0)
				continue;
			string head = shop.Name switch { "Shop" => "Shelf", "Decor" when npc == NPCID.Painter => "Beast2Decor", "Pre Hardmode Shop" => "Beast2ShopPre", "Hardmode Shop" => "Beast2ShopHard", "Post Moon Lord Shop" => "Beast2ShopLast", _ => "=" + shop.Name };
			// what is still free under other notes decides how much of the shop goes there
			float room = Spare(424);
			var parts = Counter.Cut(stalls, 424, room >= 170 ? room - 50 : 424, 424, seed);
			for (int i = 0; i < parts.Count; i++)
			{
				// what goes on never stands before its beginning
				dense = i == 0;
				Head(i == 0 ? head : parts[i].title != null ? "=" + parts[i].title : "Beast2More", i > 0, parts[i].make, new[] { 424f });
			}
			dense = true;
		}
	}

	/// <summary>Height of the largest place of this width that is still free on the pages of the article.</summary>
	private static float Spare(float w)
	{
		float best = 0;
		foreach (var p in pages)
			for (float y = 0; y < Page.Height - best; y += 12)
			{
				float h = best + 12;
				while (y + h <= Page.Height && (p.Sheet.Free(0, y, w, h) || p.Sheet.Free(Page.Width - w, y, w, h)))
					(best, h) = (h, h + 12);
			}
		return best;
	}

	private static readonly HashSet<string> late = new[] { "MechBossAny", "Plantera", "Golem", "Twins", "Destroyer", "SkeletronPrime", "MoonLord", "LunaticCultist", "Martians", "Pirates", "Pumpking", "IceQueen", "QueenSlime" }.Select(k => "Conditions.Downed" + k).ToHashSet();

	/// <summary>All conditions of one thing in one short sentence.</summary>
	private static string Words(List<Condition> l)
	{
		// a boss of Hardmode says it already
		if (l.Count > 1 && l.Any(c => late.Contains(c.Description.Key)))
			l = l.Where(c => c != Condition.Hardmode).ToList();
		var res = l.Select(Fauna.When).Where(t => !string.IsNullOrEmpty(t)).Distinct().ToList();
		foreach (string start in new[] { "После победы над ", "After defeating " })
			if (res.Where(t => t.StartsWith(start)).ToList() is { Count: > 1 } same)
			{
				int at = res.IndexOf(same[0]);
				res.RemoveAll(same.Contains);
				var names = same.Select(t => t[start.Length..]).ToList();
				res.Insert(at, start + string.Join(", ", names.SkipLast(1)) + (FargoGuide.Russian ? " и " : " and ") + names[^1]);
			}
		for (int i = 1; i < res.Count; i++)
			if (res[i].Length > 1 && char.IsUpper(res[i][0]) && !char.IsUpper(res[i][1]))
				res[i] = char.ToLower(res[i][0]) + res[i][1..];
		return string.Join(", ", res);
	}
}
