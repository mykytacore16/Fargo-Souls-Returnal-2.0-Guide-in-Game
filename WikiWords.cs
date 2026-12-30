using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.GameContent.UI;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Conditions of drops, shops and recipes in a few plain words. What the game says about them is often long, so the usual ones are written by hand.</summary>
internal static class When
{
	private class File
	{
		public Dictionary<string, string[]> words = new(), foe = new();
		/// <summary>Effects a hit puts on an enemy: effect, chance in percent, seconds from and to. By item and by projectile.</summary>
		public Dictionary<string, float[][]> item = new(), shot = new();
	}
	private static File file;
	private static File Data => file ??= System.Text.Json.JsonSerializer.Deserialize<File>(ModContent.GetInstance<FargoGuide>().GetFileBytes("Assets/when.json"), new System.Text.Json.JsonSerializerOptions { IncludeFields = true });

	private static string Own(string key) => Data.words.TryGetValue(key, out var w) ? w[FargoGuide.Russian ? 0 : 1] : null;
	/// <summary>What an effect does to an enemy, or null.</summary>
	public static string Foe(int buff) => Data.foe.TryGetValue(buff.ToString(), out var w) ? w[FargoGuide.Russian ? 0 : 1] : null;
	public static float[][] Hits(int item, int shot) => Data.item.GetValueOrDefault(item.ToString()) ?? (shot > 0 ? Data.shot.GetValueOrDefault(shot.ToString()) : null) ?? Array.Empty<float[]>();

	/// <param name="other">The drop belongs to a world with the other evil, so that has to be said.</param>
	public static string Words(List<IItemDropRuleCondition> l, bool other)
	{
		if (l == null)
			return "";
		var res = new List<string>();
		foreach (var c in l)
		{
			string n = c.GetType().Name.Replace("AndNotExpert", ""), t = Own(n);
			if (n is "IsCrimson" or "IsCorruption")
				t = other && n == "IsCrimson" != WorldGen.crimson ? t : "";
			else if (t == null)
				try { t = Plain(c.GetConditionDescription()); }
				catch { t = ""; }
			else if (n == "RuntimeDropCondition")
			{
				// its text was written in the language in which the game was started
				if (c.GetConditionDescription() is { } d && (d.Contains("Вечност") || d.Contains("Eternity")))
					t += ", " + FargoGuide.T("SrcInEternity");
			}
			else if (t.Contains("{0}"))
				t = string.Format(t, c.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Select(f => f.GetValue(c)).FirstOrDefault(v => v is string or int));
			if (!string.IsNullOrEmpty(t) && !res.Contains(t))
				res.Add(t);
		}
		return string.Join(", ", res);
	}

	public static string Words(IEnumerable<Condition> l) => string.Join(", ", (l ?? Array.Empty<Condition>()).Select(One).Where(t => t.Length > 0).Distinct());

	public static string One(Condition c)
	{
		try { return Own(c.Description.Key) ?? Plain(c.Description.Value); }
		catch { return ""; }
	}

	/// <summary>A sentence of the game made into a part of ours.</summary>
	private static string Plain(string s)
	{
		if (string.IsNullOrWhiteSpace(s))
			return "";
		s = Info.Clean(s).Trim().TrimEnd('.');
		foreach (string p in new[] { "Предметы: ", "Это шанс выпадения ", "Выпадает ", "Drops: ", "Dropped ", "Drops ", "This is the ", "This is a " })
			if (s.StartsWith(p))
				s = s[p.Length..];
		s = Low(s);
		foreach (var (a, b) in FargoGuide.Russian ? turns : english)
			s = System.Text.RegularExpressions.Regex.Replace(s, a, b);
		return s;
	}

	private static readonly (string, string)[] english =
	{
		("in an? (.+?) biome", "in the $1"), ("in The (.+?) biome", "in the $1"), ("^when the player has an? (.+) in their inventory", "if you carry a $1"),
		(@"^when the player has a golf score of (\d+) or more", "with a golf score of $1"), (@"^when the Bestiary has been filled to at least (\d+)%", "when $1% of the Bestiary is filled"),
	};

	/// <summary>Phrases of the Russian game said in a shorter way.</summary>
	private static readonly (string, string)[] turns =
	{
		("[Вв] сложном режиме", "в хардмоде"), ("сложного режима", "хардмода"), ("После победы", "после победы"), ("[Вв] искажении", "в Порче"), ("в режиме Вечность", "в Вечности"),
		("в генерации мира", "в мире"), ("^когда в инвентаре находится ", "если у вас есть "), ("^когда в инвентаре не менее 1 платиновой монеты", "если у вас есть платиновая монета"),
		(@"^когда игрок набирает (\d+) или более очков в гольфе", "за $1 очков в гольфе"), (@"^когда бестиарий заполнен хотя бы на (\d+)%", "если бестиарий заполнен на $1%"), ("^когда бестиарий", "если бестиарий"),
		("^когда в мире присутствует ", "если в мире живёт "), ("^после того, как вы подобрали", "когда вы уже подобрали"), (@"^когда у игрока не менее (\d+) ед. максимального здоровья", "если у вас от $1 здоровья"), (@"^когда у игрока не менее (\d+) ед. максимальной маны", "если у вас от $1 маны"),
		("^когда игрок находится в команде в мультиплеере", "если вы в команде"), ("^во время кровавой луны$", "в кровавую луну"), ("^во время (полнолуния|новолуния)$", "в $1"), ("в полнолуния", "в полнолуние"), ("в новолуния", "в новолуние"), ("^во время Хэллоуина", "на Хэллоуин"), ("^во время Рождества", "на Рождество"),
	};

	/// <summary>The first letter small: the words go on after a comma.</summary>
	public static string Low(string s) => s.Length > 1 && char.IsUpper(s[0]) && !char.IsUpper(s[1]) ? char.ToLower(s[0]) + s[1..] : s;
	public static string Up(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s[1..] : s;
	/// <summary>A whole sentence.</summary>
	public static string Line(string s) => s.Length == 0 ? s : Up(s) + (s[^1] is '.' or '!' or '?' ? "" : ".");
}

/// <summary>Chances and amounts in words.</summary>
internal static class Odds
{
	/// <summary>How many fall at once, empty for one.</summary>
	public static string Amount(Drop d) => d.Max <= 1 ? "" : d.Min == d.Max ? "×" + d.Max : "×" + d.Min + "–" + d.Max;
	/// <summary>Chance in this world. A thing that falls only elsewhere shows its first chance there.</summary>
	public static float Rate(Drop d) => d.By[Progress.Mode] > 0 ? d.Rate : d.By.FirstOrDefault(r => r > 0) is > 0 and var r ? r : d.Rate;
	public static string Say(Drop d) => Pages.Pct(Rate(d)) + (Amount(d) is { Length: > 0 } n ? " " + n : "");

	private static string Modes(IEnumerable<int> l) => string.Join(" " + FargoGuide.T("SrcAnd") + " ", l.Select(m => FargoGuide.T("SrcMode" + m)));

	/// <summary>Difficulties without which it never falls, or null.</summary>
	public static string Only(Drop d, bool eternity = false)
	{
		if (eternity)
			return d.Free.Length > 0 ? FargoGuide.T("SrcEternityOr", Modes(d.Free)) : FargoGuide.T("SrcEternity");
		var yes = Enumerable.Range(0, 3).Where(m => d.By[m] > 0).ToList();
		return yes.Count is 0 or 3 ? null : FargoGuide.T("SrcOnly", Modes(yes));
	}

	/// <summary>The chance in the other difficulties, if it differs there.</summary>
	public static string Else(Drop d)
	{
		float now = Rate(d);
		var l = Enumerable.Range(0, 3).Where(m => d.By[m] > 0 && Pages.Pct(d.By[m]) != Pages.Pct(now)).GroupBy(m => Pages.Pct(d.By[m])).Select(g => FargoGuide.T("SrcIn", Modes(g), g.Key));
		return string.Join(", ", l);
	}

	/// <summary>What else is to be said about a drop beside its chance.</summary>
	public static string Notes(Drop d, bool eternity) => string.Join(", ", new[] { d.When, eternity && d.Free.Length == 0 ? null : Only(d, eternity), eternity || Else(d).Length == 0 ? null : FargoGuide.T("SrcOdds", Else(d)) }.Where(t => !string.IsNullOrEmpty(t)));

	/// <summary>Everything about one line of a drop table, for a hint under the mouse.</summary>
	public static string Whole(Drop d) => string.Join(", ", new[] { Say(d), d.Bag ? FargoGuide.T("FromBag") : null, d.When, Only(d), Else(d) }.Where(t => !string.IsNullOrEmpty(t)));
}

/// <summary>What a thing costs, as coins or as the money of this very trader.</summary>
internal static class Price
{
	private static readonly FieldInfo units = typeof(CustomCurrencySystem).GetField("_valuePerUnit", BindingFlags.Instance | BindingFlags.NonPublic);

	/// <summary>Numbers and what is counted: coins, medals.</summary>
	public static List<(int n, int item)> Parts(Item i)
	{
		var l = new List<(int, int)>();
		int v = Sources.Cost(i);
		if (i.shopSpecialCurrency != -1)
		{
			try
			{
				if (CustomCurrencyManager.TryGetCurrencySystem(i.shopSpecialCurrency, out var s) && units?.GetValue(s) is Dictionary<int, int> { Count: > 0 } u)
				{
					var (item, worth) = u.MinBy(q => q.Value);
					l.Add(((int)Math.Ceiling(v / (double)Math.Max(1, worth)), item));
				}
			}
			catch { }
			return l;
		}
		foreach (var (coin, n) in new[] { (ItemID.PlatinumCoin, 1000000), (ItemID.GoldCoin, 10000), (ItemID.SilverCoin, 100), (ItemID.CopperCoin, 1) })
		{
			if (v / n > 0)
				l.Add((v / n, coin));
			v %= n;
		}
		return l;
	}

	/// <summary>The price in words.</summary>
	public static string Words(Item i)
	{
		if (i.shopSpecialCurrency == -1)
			return Pages.Coins(Sources.Cost(i));
		return Parts(i) is { Count: > 0 } l ? Lang.GetItemNameValue(l[0].item) + " ×" + l[0].n : FargoGuide.T("OtherMoney");
	}
}

/// <summary>Crafting stations: which things stand for one, what is made there, which other ones replace it.</summary>
internal static class Stations
{
	private static Dictionary<int, List<int>> items, made, better;
	private static readonly Dictionary<string, string> names = new();

	private static void Build()
	{
		if (items != null)
			return;
		(items, made, better) = (new(), new(), new());
		static List<int> At(Dictionary<int, List<int>> d, int k) => d.TryGetValue(k, out var l) ? l : d[k] = new();
		foreach (var (t, i) in ContentSamples.ItemsByType.OrderBy(q => q.Key))
			if (t > 0 && i.createTile >= 0 && !ItemID.Sets.Deprecated[t])
				At(items, i.createTile).Add(t);
		foreach (var r in Main.recipe)
			if (r is { Disabled: false } && !r.createItem.IsAir && !(r.requiredItem.Count == 1 && ItemID.Sets.BossBag[r.requiredItem[0].type]))
				foreach (int tile in r.requiredTile)
					if (tile >= 0 && At(made, tile) is var l && (l.Count == 0 || l[^1] != r.createItem.type))
						l.Add(r.createItem.type);
		foreach (int k in made.Keys.ToList())
			made[k] = made[k].Distinct().ToList();
		// the same list the game walks through when it looks what stands near the player
		foreach (var (from, to) in new[] { (77, 17), (302, 17), (133, 17), (133, 77), (134, 16), (354, 14), (469, 14), (487, 14), (355, 13), (355, 14) })
			At(better, to).Add(from);
		for (int t = TileID.Count; t < TileLoader.TileCount; t++)
			foreach (int to in TileLoader.GetTile(t)?.AdjTiles ?? Array.Empty<int>())
				if (to != t)
					At(better, to).Add(t);
	}

	/// <summary>Things that are put down as this tile.</summary>
	public static List<int> Items(int tile) { Build(); return tile == TileID.Bottles ? bottles : items.GetValueOrDefault(tile) ?? new(); }
	/// <summary>Any bottle on a table will do, but there is no need to show all of them.</summary>
	private static readonly List<int> bottles = new() { ItemID.Bottle, ItemID.AlchemyTable };
	/// <summary>Everything that is made at it.</summary>
	public static List<int> Made(int tile) { Build(); return made.GetValueOrDefault(tile) ?? new(); }
	/// <summary>Stations that do its work too.</summary>
	public static List<int> Better(int tile) { Build(); return better.GetValueOrDefault(tile) ?? new(); }
	/// <summary>Stations whose work this one does too.</summary>
	public static List<int> Worse(int tile) { Build(); return better.Where(q => q.Value.Contains(tile)).Select(q => q.Key).ToList(); }

	/// <summary>Iron or Lead Anvil: all things that will do, in one name.</summary>
	public static string Name(int tile)
	{
		if (tile == TileID.DemonAltar)
			return FargoGuide.T("Altar");
		string key = tile + Terraria.Localization.Language.ActiveCulture.Name;
		if (names.TryGetValue(key, out var n))
			return n;
		if (tile == TileID.Bottles)
			return names[key] = FargoGuide.T("SrcBottles", Lang.GetItemNameValue(ItemID.AlchemyTable));
		var l = Items(tile);
		string map = Lang.GetMapObjectName(Terraria.Map.MapHelper.TileToLookup(tile, 0));
		if (l.Count == 2 && Lang.GetItemNameValue(l[0]) is var a && Lang.GetItemNameValue(l[1]) is var b && a != b)
		{
			string[] p = a.Split(' '), q = b.Split(' ');
			string or = " " + FargoGuide.T("SrcOr") + " ";
			string Small(string s) => FargoGuide.Russian ? When.Low(s) : s;
			n = p.Length == q.Length && p.Length > 1 && p[^1] == q[^1] ? string.Join(" ", p[..^1]) + or + Small(b) : a + or + Small(b);
		}
		else
			n = l.Count > 2 && map.Length > 0 ? map : l.Count > 0 ? Lang.GetItemNameValue(l[0]) : map;
		return names[key] = n;
	}
}
