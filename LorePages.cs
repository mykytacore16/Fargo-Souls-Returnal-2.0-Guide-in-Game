using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>What was measured in the game or written by hand about the world: effects, places, articles. All of it lies in Assets/lore.json.</summary>
internal class LoreData
{
	/// <summary>t: what it does to the player, foe: to an enemy. by: who puts it on you, [creature, 0 always 1 Expert 2 Eternity, seconds from, seconds to]. arms: weapons that put it on enemies. guard: what keeps it away.</summary>
	public class Fx { public string[] t, foe, arms, guard, src; public JsonElement[][] by; }
	/// <summary>t: what the place is, when: when it is safe there, ev: dangers of Eternity Mode, save: what helps, any: what every enemy there may drop, c: chapter that tells more.</summary>
	public class Land { public string[] t, when, save, fish; public string[][] ev, any; public string c; }
	public class Part
	{
		/// <summary>k: text, list, steps, table, lanes, chain, facts, heap, photo, note, plan or the name of something that is counted from the game.</summary>
		public string k, p, d;
		/// <summary>A drawing of blocks, for the finder of the Shimmer: how it looks when the lake is at the right.</summary>
		public Scheme plan;
		public string[] h, t, it;
		public string[][] l;
		public float[] w;
		public Row[] r;
	}
	/// <summary>i: picture of the row (item, n:creature, b:effect), c: cells or a text, it: things.</summary>
	public class Row { public string i; public string[] t, it; public string[][] c; }
	public class Article { public string k, i, mood; public string[] n, s; public Part[] b; }

	public Dictionary<string, string[]> names = new();
	public Dictionary<string, Fx> fx = new();
	public Dictionary<string, Land> land = new();
	public Article[] art = Array.Empty<Article>();

	private static LoreData all;
	private static readonly object gate = new();
	public static LoreData All
	{
		get
		{
			lock (gate)
				return all ??= JsonSerializer.Deserialize<LoreData>(Studio.Read(ModContent.GetInstance<FargoGuide>(), "Assets/lore.json"), new JsonSerializerOptions { IncludeFields = true });
		}
	}

	/// <summary>Number of a thing (3507 or Mod/Name), of a creature (n:50) or of an effect (b:24), 0 if its mod is not there.</summary>
	public static int Id(string s)
	{
		if (string.IsNullOrEmpty(s))
			return 0;
		string v = s.Length > 1 && s[1] == ':' ? s[2..] : s;
		bool plain = int.TryParse(v, out int n);
		if (s.StartsWith("n:"))
			return -(plain ? n : ModContent.TryFind(v, out ModNPC npc) ? npc.Type : 0);
		if (s.StartsWith("b:"))
			return (plain ? n : v.StartsWith("Terraria/") ? int.Parse(v[9..]) : ModContent.TryFind(v, out ModBuff b) ? b.Type : 0) is > 0 and var id ? Lore.Buff(id) : 0;
		return plain ? n : GuideData.Item(v);
	}

	private static readonly Regex mark = new(@"\{([inbp]:|)([^}]+)\}", RegexOptions.Compiled);
	/// <summary>The text in the language of the game. {i:29} becomes the name of the thing, so a name is always the one the player sees.</summary>
	public static string Say(string[] t) => t == null ? "" : mark.Replace(t[FargoGuide.Russian ? 0 : 1], m => m.Groups[1].Value == "p:" ? Lang.prefix[int.Parse(m.Groups[2].Value)].Value : WorldMark.Name(Id((m.Groups[1].Value == "i:" ? "" : m.Groups[1].Value) + m.Groups[2].Value)));
}

/// <summary>Reads the texts while the player is still in the menu.</summary>
public class LoreSystem : ModSystem
{
	public override void PostSetupRecipes()
	{
		if (!Main.dedServ)
			Task.Run(() =>
			{
				// the texts and the kinds of all effects are ready before the book is opened
				try { _ = LoreData.All; foreach (int b in Effects.Shown()) Effects.Kind(b); } catch { }
			});
	}
}

internal static partial class Lore
{
	public static LoreData.Article Article(int page) => page - Index - 1 is var i && i >= 0 && i < LoreData.All.art.Length ? LoreData.All.art[i] : null;
	/// <summary>Page of an article by its key.</summary>
	public static int Page(string key) => Array.FindIndex(LoreData.All.art, a => a.k == key) is >= 0 and var i ? Index + 1 + i : 0;

	/// <summary>Name of a page for its title, the footer and the way back.</summary>
	public static string Name(int page) => page == Road ? FargoGuide.T("Road") : page == Settings ? FargoGuide.T("Settings") : IsBuff(page) ? Effects.Name(page - Buffs) : Article(page) is { } a ? LoreData.Say(a.n) : FargoGuide.T("Lore");
	/// <summary>Chapter whose colours and drawings suit the page.</summary>
	public static string Mood(int page) => IsBuff(page) ? Effects.Mood(page - Buffs) : Article(page)?.mood ?? "contents";
	/// <summary>Everything the search has to know: page, name, name in the other language.</summary>
	public static IEnumerable<(int page, string name, string other)> All()
	{
		yield return (Index, FargoGuide.T("Lore"), null);
		int other = FargoGuide.Russian ? 1 : 0;
		for (int i = 0; i < LoreData.All.art.Length; i++)
			yield return (Index + 1 + i, LoreData.Say(LoreData.All.art[i].n), LoreData.All.art[i].n[other]);
		// one name for several steps of the same effect is found once
		var seen = new HashSet<string>();
		foreach (int b in Effects.Shown())
			if (seen.Add(Effects.Name(b)))
				yield return (Buffs + b, Effects.Name(b), LoreData.All.names.GetValueOrDefault(Effects.Key(b))?[other]);
	}
	public static List<Page> Build(int page) => page == Road ? Pages.WholeRoad() : page == Settings ? Pages.Options() : IsBuff(page) ? Pages.Effect(page - Buffs) : Article(page) is { } a ? Pages.Article(a, page) : Pages.Lore();
}

internal static partial class Pages
{
	/// <summary>The list of articles and the index of effects.</summary>
	public static List<Page> Lore()
	{
		Start("contents");
		dense = true;
		supply = 0;
		New(0);
		var h = new Heading(FargoGuide.T("Lore"), .70f, 9);
		Put(h, 14, 0);
		sheet.Mark(0, 0, Page.Width, h.H + 4);
		floor = h.H + 8;
		last = Vector2.Zero;
		Place(w => new TextBlock(FargoGuide.T("LoreText"), .90f, Book.Ink, w), 400, 430);
		var art = LoreData.All.art;
		// the articles stay together in their order, nothing gets between them
		for (int i = 0; i < art.Length; i += 6)
		{
			int from = i, seed = note;
			note += 6;
			Place(w => new Grid(Enumerable.Range(from, Math.Min(6, art.Length - from)).Select(n => (Func<float, Block>)(z => new WorldTitle(art[n], global::FargoGuide.Lore.Index + 1 + n, seed + n - from, z))), w), 424);
		}
		foreach (var (kind, all) in Effects.Groups())
		{
			int seed = note++;
			var l = all;
			var widths = l.Count > 40 ? new[] { 424f } : l.Count > 16 ? new[] { 312f, 360, 424 } : l.Count > 6 ? new[] { 212f, 260, 312 } : new[] { 170f, 212 };
			Head("LoreFx" + kind, w => new WorldIcons(l.Select(global::FargoGuide.Lore.Buff).ToList(), seed, w), widths);
		}
		return End();
	}
}

/// <summary>Article in the list: its picture, its name and what it is about.</summary>
internal class WorldTitle : Block
{
	private readonly int page, item, seed;
	private readonly List<string> name, text;
	private const float Box = 50, S = .96f, L = 22, NS = .80f, NL = 18.4f;
	public WorldTitle(LoreData.Article a, int page, int seed, float w)
	{
		this.page = page;
		this.seed = seed;
		item = LoreData.Id(a.i);
		W = w;
		name = Fit(LoreData.Say(a.n), w - Box - 10, S);
		text = Fit(LoreData.Say(a.s), w - Box - 10, NS);
		H = Math.Max(Box, name.Count * L + 3 + text.Count * NL) + 6;
		Tilt = Lean(seed, .014f);
	}
	public override IEnumerable<int> Things => WorldMark.Real(new[] { item });
	public override void Draw(float x, float y)
	{
		bool on = Book.In(x - 2, y - 2, W + 4, H);
		Book.Blot(x - 5, y - 4, Box + 10, Box + 10, seed, on ? .42f : .28f);
		// the whole row opens the article, not the card of the thing
		bool mouse = Book.Mouse;
		Book.Mouse = false;
		WorldMark.Draw(item, x + 2, y + 2, Box - 4);
		Book.Mouse = mouse;
		var c = on ? Book.Red : Book.Accent;
		Text(name, x + Box + 10, y, S, L, c);
		Book.Under(x + Box + 10, y + name.Count * L - 1, Book.Width(name[^1], S), c * (on ? 1 : .7f), on ? 2 : 1.3f, seed);
		Text(text, x + Box + 10, y + name.Count * L + 3, NS, NL, Book.Ink);
		if (on)
			Book.Lead(page);
	}
}
