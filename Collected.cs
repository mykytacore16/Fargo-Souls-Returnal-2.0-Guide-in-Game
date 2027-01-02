using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

internal enum Got { No, Craftable, Before, Now }

/// <summary>What the character has or had. It works for worlds started long before this mod: Mutant Mod keeps a list of every item a character ever owned.</summary>
internal static class Collected
{
	private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
	private static readonly HashSet<int> now = new(), before = new();
	private static readonly Dictionary<int, Got> state = new();
	private static ulong frame;
	private static bool fresh;
	private static FieldInfo owned;
	private static bool noMutant, noStorage;
	private static readonly Dictionary<int, int> stored = new();
	/// <summary>How many lie in Magic Storage, as it was looked at last.</summary>
	public static int Stored(int type) => stored.GetValueOrDefault(type);
	public static IEnumerable<int> Kept => stored.Keys;

	public static void Reset() => fresh = false;

	public static Got State(int type)
	{
		if (!fresh || Main.GameUpdateCount - frame > 90)
			Refresh();
		if (state.TryGetValue(type, out var g))
			return g;
		return state[type] = now.Contains(type) ? Got.Now : before.Contains(type) ? Got.Before : Book.CanCraft(type) ? Got.Craftable : Got.No;
	}

	public static Got State(IEnumerable<int> types) => types.Max(State);

	/// <summary>Is or was in the bags of this character.</summary>
	public static bool Had(int type)
	{
		if (!fresh)
			Refresh();
		return now.Contains(type) || before.Contains(type);
	}

	private static void Refresh()
	{
		fresh = true;
		frame = Main.GameUpdateCount;
		now.Clear();
		before.Clear();
		state.Clear();
		var p = Main.LocalPlayer;
		void Add(IEnumerable<Item> l, bool craftedOnly = false)
		{
			foreach (var i in l)
				if (i is { IsAir: false } && (!craftedOnly || GuideData.ByType.TryGetValue(i.type, out var e) && e.cr == 1))
					now.Add(i.type);
		}
		foreach (var l in new[] { p.inventory, p.armor, p.dye, p.miscEquips, p.miscDyes, p.bank.item, p.bank2.item, p.bank3.item, p.bank4.item })
			Add(l);
		foreach (var l in p.Loadouts)
		{
			Add(l.Armor);
			Add(l.Dye);
		}
		// a chest may hold loot nobody has seen yet, so only things that can not be found are counted there
		foreach (var c in Main.chest)
			if (c?.item != null)
				Add(c.item, true);
		stored.Clear();
		var kept = Storage();
		foreach (var i in kept)
			if (i is { IsAir: false })
				stored[i.type] = stored.GetValueOrDefault(i.type) + i.stack;
		Add(kept);
		foreach (int t in EverOwned())
			before.Add(t);
		// a thing made of other things: its parts were made too
		foreach (int t in now.Concat(before).ToList())
			Parts(t, 0);
	}

	private static void Parts(int type, int depth)
	{
		if (depth > 8 || !GuideData.ByType.TryGetValue(type, out var e) || e.cr != 1 || e.HasSource)
			return;
		var r = GuideData.Recipes(type);
		if (r.Count != 1)
			return;
		foreach (var q in r[0].requiredItem)
			if (GuideData.Variants(r[0], q.type).Count() == 1 && GuideData.ByType.ContainsKey(q.type) && before.Add(q.type))
				Parts(q.type, depth + 1);
	}

	/// <summary>Mutant Mod: FargoPlayer.ItemHasBeenOwned.</summary>
	private static IEnumerable<int> EverOwned()
	{
		if (noMutant)
			yield break;
		bool[] l = null;
		try
		{
			if (ModContent.TryFind("Fargowiltas/FargoPlayer", out ModPlayer t))
			{
				owned ??= t.GetType().GetField("ItemHasBeenOwned", Any);
				l = owned?.GetValue(Main.LocalPlayer.GetModPlayer(t)) as bool[];
			}
		}
		catch (Exception e) { ModContent.GetInstance<FargoGuide>().Logger.Warn("Owned items: " + e.Message); }
		if (l == null)
		{
			noMutant = true;
			yield break;
		}
		for (int i = 1; i < l.Length; i++)
			if (l[i])
				yield return i;
	}

	/// <summary>Items kept in Magic Storage.</summary>
	private static List<Item> Storage()
	{
		var res = new List<Item>();
		if (noStorage || !ModLoader.HasMod("MagicStorage"))
			return res;
		try
		{
			foreach (var te in TileEntity.ByID.Values)
				if (te.GetType().Name == "TEStorageHeart" && te.GetType().GetMethod("GetStoredItems", Any, Type.EmptyTypes)?.Invoke(te, null) is IEnumerable l)
					res.AddRange(l.OfType<Item>());
		}
		catch (Exception e)
		{
			noStorage = true;
			ModContent.GetInstance<FargoGuide>().Logger.Warn("Magic Storage: " + e.Message);
		}
		return res;
	}
}

/// <summary>One shelf of one shop: what it costs there and when it is there.</summary>
internal record Offer(int Npc, Item Item, string When, bool Always);

/// <summary>Who drops or sells an item in the current world.</summary>
internal static class Sources
{
	private static readonly Dictionary<int, List<(int npc, Drop d, bool ev)>> drops = new();
	private static readonly Dictionary<int, List<(int npc, Drop d)>> far = new();
	private static readonly Dictionary<int, List<Offer>> shops = new();
	private static readonly Dictionary<int, List<(int box, Drop d)>> boxes = new();
	private static readonly Dictionary<int, Drop> any = new();
	private static string built;

	private static List<T> At<T>(Dictionary<int, List<T>> all, int type) => all.TryGetValue(type, out var l) ? l : all[type] = new();

	private static void Build()
	{
		string key = Main.GameMode + "|" + Progress.Mode + "|" + Progress.Eternity + "|" + Main.worldID + "|" + Terraria.Localization.Language.ActiveCulture.Name;
		if (built == key)
			return;
		built = key;
		drops.Clear();
		far.Clear();
		hunts.Clear();
		shops.Clear();
		boxes.Clear();
		any.Clear();
		for (int n = 1; n < NPCLoader.NPCCount; n++)
		{
			var (here, eternal, other) = Progress.Loots(n);
			foreach (var d in here)
				At(drops, d.Type).Add((n, d, false));
			foreach (var d in eternal)
				At(drops, d.Type).Add((n, d, true));
			foreach (var d in other)
				At(far, d.Type).Add((n, d));
		}
		foreach (var l in drops.Values)
			l.Sort((a, b) => a.ev != b.ev ? a.ev.CompareTo(b.ev) : b.d.Rate.CompareTo(a.d.Rate));
		foreach (var d in Progress.Anywhere())
			any[d.Type] = d;
		foreach (var s in NPCShopDatabase.AllShops)
			foreach (var e in s.ActiveEntries)
				if (e.Item is { IsAir: false } it)
				{
					var l = At(shops, it.type);
					string when = When.Words(e.Conditions);
					// one trader may have the same thing twice, each time for another occasion
					int twin = l.FindIndex(o => o.Npc == s.NpcType && Cost(o.Item) == Cost(it));
					if (twin < 0)
						l.Add(new Offer(s.NpcType, it, when, s.NpcType != NPCID.TravellingMerchant));
					else if (when.Length == 0 || l[twin].When.Length == 0)
						l[twin] = l[twin] with { When = "" };
					else if (!l[twin].When.Contains(when))
						l[twin] = l[twin] with { When = l[twin].When + " " + FargoGuide.T("SrcOr") + " " + when };
				}
		foreach (var (t, l) in shops.ToList())
			shops[t] = l.OrderBy(o => !o.Always).ThenBy(o => o.When.Length > 0).ThenBy(o => o.Item.shopSpecialCurrency != -1).ThenBy(o => Cost(o.Item)).ToList();
		foreach (int t in ContentSamples.ItemsByType.Keys)
			if (t > 0 && !ItemID.Sets.BossBag[t])
				foreach (var d in Progress.Inside(t))
					At(boxes, d.Type).Add((t, d));
	}

	public static int Cost(Item i) => i.shopCustomPrice ?? i.value;

	public static List<(int npc, Drop d, bool ev)> Drops(int type)
	{
		Build();
		return drops.TryGetValue(type, out var l) ? l : new();
	}

	/// <summary>Creatures that drop it only in another difficulty or in a world with the other evil.</summary>
	public static List<(int npc, Drop d)> Far(int type)
	{
		Build();
		return far.TryGetValue(type, out var l) ? l : new();
	}

	/// <summary>Any enemy in the right place may drop it, or null.</summary>
	public static Drop Anyone(int type)
	{
		Build();
		return any.GetValueOrDefault(type);
	}

	private static readonly Dictionary<int, List<(int npc, int part, float rate)>> hunts = new();

	/// <summary>
	/// Creatures to hunt for a crafted thing, each with the exact part it drops: the part may be needed only for an ingredient.
	/// Without this a creature stood next to the whole thing, as if it dropped all of it.
	/// </summary>
	public static List<(int npc, int part, float rate)> Hunt(int type)
	{
		Build();
		if (hunts.TryGetValue(type, out var l))
			return l;
		l = hunts[type] = new();
		var seen = new HashSet<int> { type };
		void Look(int t, int depth)
		{
			foreach (var r in GuideData.Recipes(t).Take(1))
				foreach (var q in r.requiredItem)
				{
					if (l.Count > 3 || !seen.Add(q.type) || GuideData.Variants(r, q.type).Skip(1).Any())
						continue;
					var d = Drops(q.type);
					// ore is dug, nobody waits for a boss who happens to drop it
					if (Origin.Of(q.type)?.k == "world")
						continue;
					bool made = GuideData.Recipes(q.type).Count > 0;
					// what every second creature drops is not worth a hunt
					if (d.Count is > 0 and < 14 && d[0].d.Rate >= .004f && !ItemID.Sets.BossBag[q.type] && q.type != ItemID.Gel)
						l.Add((d[0].npc, q.type, d[0].d.Rate));
					else if (made && depth < 2 && q.type < ItemID.Count)
						Look(q.type, depth + 1);
				}
		}
		Look(type, 0);
		l.Sort((a, b) => a.rate.CompareTo(b.rate));
		return l;
	}

	public static int Shop(int type) => Sellers(type) is { Count: > 0 } l ? l[0].Npc : 0;

	/// <summary>Everybody who sells it: first those who always have it, the cheapest before the others.</summary>
	public static List<Offer> Sellers(int type)
	{
		Build();
		return shops.TryGetValue(type, out var l) ? l : new();
	}

	/// <summary>Crates, presents and other things that may contain it, the best first.</summary>
	public static List<(int box, Drop d)> Boxes(int type)
	{
		Build();
		return boxes.TryGetValue(type, out var l) ? l.OrderByDescending(q => q.d.Rate).ToList() : new();
	}

	/// <summary>"Enemies of the Dungeon" says too little when somebody has to be looked for: the names are added.</summary>
	public static string Named(IEnumerable<int> types, string s)
	{
		if (s == null || !s.StartsWith("Падает с врагов Темницы") && !s.StartsWith("Dropped by Dungeon enemies"))
			return s;
		var who = types.SelectMany(t => Drops(t).Where(q => !q.ev).Select(q => Lang.GetNPCNameValue(q.npc)).Distinct().Take(3)).Distinct().Take(4).ToList();
		return who.Count == 0 ? s : s + " " + FargoGuide.T("A2Who", string.Join(", ", who));
	}
}
