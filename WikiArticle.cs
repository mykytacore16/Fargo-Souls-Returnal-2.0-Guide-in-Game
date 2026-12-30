using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

internal static partial class Pages
{
	/// <summary>An article about how the world works. Its parts are written in lore.json, everything that the game can count is counted here.</summary>
	public static List<Page> Article(LoreData.Article a, int page)
	{
		Start(a.mood ?? "contents");
		rng = new Random(a.k.Aggregate(5, (h, c) => unchecked(h * 31 + c)));
		theme0 = theme0.OrderBy(_ => rng.Next()).ToList();
		Subject(a.k);
		facts = new();
		mobs = new();
		left = new();
		kinds = false;
		dense = true;
		supply = 0;
		New(0);
		string name = LoreData.Say(a.n);
		var h = new Heading(name, .70f, name.Length + 3);
		Put(h, R(0, 14), 0);
		sheet.Mark(0, 0, Page.Width, h.H + 4);
		floor = h.H + 8;
		last = Vector2.Zero;
		foreach (var p in a.b)
			try { Part(p); }
			catch (Exception e) { ModContent.GetInstance<FargoGuide>().Logger.Warn("Article " + a.k + ", " + p.k + ": " + e.Message); }
		Round(new[] { int.MinValue }, Onward(a.k));
		return End();
	}

	private static readonly float[] words = { 206, 250, 300, 360, 430 };

	/// <summary>Puts a block down with the title of its part, or without one.</summary>
	private static void Under(LoreData.Part p, Func<float, Block> make, params float[] widths) => Under(LoreData.Say(p.h), After(p, make), p.w ?? widths);
	/// <summary>Words that belong to a block stand right under it and never go to another page.</summary>
	private static Func<float, Block> After(LoreData.Part p, Func<float, Block> make) => p.t == null || p.k is "text" or "note" ? make : w => new Pile(new[] { make(w), new TextBlock(LoreData.Say(p.t), .86f, Book.Ink, Math.Max(w, 200)) }, 9);
	private static void Under(string title, Func<float, Block> make, params float[] widths)
	{
		if (title.Length > 0)
			Head("=" + title, title.Length > 26, make, widths);
		else
			Place(make, widths);
	}

	/// <summary>A list that is longer than a page goes on under the same title on the next free place.</summary>
	private static void Parts<T>(LoreData.Part p, List<T> rows, Func<List<T>, Func<float, Block>> make, params float[] widths)
	{
		var f = make(rows);
		if (rows.Count > 1 && After(p, f)(widths.Max()).H > 430)
		{
			int half = (rows.Count + 1) / 2;
			Parts(new LoreData.Part { k = p.k, h = p.h }, rows.Take(half).ToList(), make, widths);
			// what goes on never stands before its beginning
			bool was = dense;
			dense = false;
			Parts(p, rows.Skip(half).ToList(), make, widths);
			dense = was;
			return;
		}
		Under(LoreData.Say(p.h), After(p, f), widths);
	}
	private static Block Grid1<T>(List<T> l, int seed, float w, Func<T, int, float, Block> one) => new Grid(l.Select((r, i) => (Func<float, Block>)(z => one(r, seed + i, z))), w);

	private static List<int> Ids(string[] l) => (l ?? Array.Empty<string>()).Select(s => LoreData.Id(s.Split('|')[0])).Where(i => i != 0).ToList();

	private static void Part(LoreData.Part p)
	{
		int seed = note;
		note += 12;
		var rows = p.r ?? Array.Empty<LoreData.Row>();
		switch (p.k)
		{
			case "text":
				Under(p, w => new TextBlock(LoreData.Say(p.t), .92f, Book.Ink, w), words);
				break;
			case "note":
				Place(w => new Note(LoreData.Say(p.t), w), p.w ?? new[] { 230f, 270, 320, 380 });
				break;
			case "list":
				Under(p, w => new Remarks(p.l.Select(LoreData.Say), seed, w), 230, 270, 320, 424);
				break;
			case "steps":
				Under(p, w => new Pile(p.l.Select((t, i) => (Block)new Step(new Bit { t = new[] { LoreData.Say(t), LoreData.Say(t) } }, i + 1, w))), 250, 300, 360, 424);
				break;
			case "danger":
				Place(w => new WorldDanger(LoreData.Say(p.h), p.l.Select(LoreData.Say), Ids(p.it), seed, w), p.w ?? new[] { 250f, 290, 340, 400 });
				break;
			case "facts":
				Parts(p, rows.ToList(), l => w => Grid1(l, seed, w, (r, n, z) => new WorldFact(LoreData.Id(r.i), LoreData.Say(r.t), n, z)), rows.Length > 2 ? new[] { 424f } : new[] { 206f, 230, 262 });
				break;
			case "entries":
				Parts(p, rows.Where(r => LoreData.Id(r.i) != 0).ToList(), l => w => Grid1(l, seed, w, (r, n, z) => new WorldEntry(LoreData.Id(r.i), LoreData.Say(r.t), n, z)), rows.Length > 2 ? new[] { 424f } : new[] { 206f, 230 });
				break;
			case "sites":
				foreach (var r in rows)
				{
					int n = note++;
					string title = r.c is { Length: > 0 } ? LoreData.Say(r.c[0]) : WorldMark.Name(LoreData.Id(r.i));
					string where = r.c is { Length: > 1 } ? Wild.Called(r.c[1][0]) : null;
					Place(w => new WorldSite(title, where, LoreData.Id(r.i), LoreData.Say(r.t), Ids(r.it), n, w), p.w ?? new[] { 424f });
				}
				break;
			case "heap":
				Heap((p.it ?? Array.Empty<string>()).Select(s => (id: LoreData.Id(s.Split('|')[0]), note: s.Contains('|') ? s[(s.IndexOf('|') + 1)..] : null)).Where(q => q.id > 0).Select(q => (new[] { q.id }, q.note)).ToList(), 46, "=" + LoreData.Say(p.h));
				break;
			case "lanes":
				Parts(p, rows.Select(r => (LoreData.Say(r.t), Ids(r.it).Select(i => (i, (string)null)).ToList())).ToList(), l => w => new WorldLanes(l, seed, w, 38, p.d == null ? 118 : float.Parse(p.d)), p.w ?? new[] { 340f, 424 });
				break;
			case "chain":
				Under(p, w => new WorldChains(rows.Select(r => (Ids(r.it), r.i == "ring")), seed, w), 330, 424);
				break;
			case "mix":
				Under(p, w => new WorldMix(rows.Select(r => (Ids(r.it)[0], Ids(r.it)[1], Ids(r.it)[2], LoreData.Say(r.t))), seed, w), 340, 424);
				break;
			case "table":
				Parts(p, rows.Select(r => (LoreData.Id(r.i), r.c.Select(LoreData.Say).ToArray())).ToList(), l => w => new WorldTable(p.l.Select(LoreData.Say).ToArray(), p.w ?? p.l.Select(_ => 1f).ToArray(), l, seed, w), 424f);
				break;
			case "ledger":
				Under(LoreData.Say(p.h), w => new WorldLedger(rows.Select(r => (LoreData.Say(r.c[0]), LoreData.Say(r.c[1]))), seed, w), 230, 262, 300);
				break;
			case "photo":
				if (Wild.Called(p.p) is { } place && Wild.View(place) != null)
					Place(w => new Photo(place, LoreData.Id(p.d) is < 0 and var npc ? -npc : 0, w, seed), p.w ?? new[] { 200f, 220, 240 });
				break;
			case "effects":
				Under(p, w => new Grid(rows.Select((r, i) => (Func<float, Block>)(z => new BuffWay(LoreData.Id(r.i) - global::FargoGuide.Lore.Buffs, LoreData.Say(r.t), seed + i, z))), w), rows.Length > 2 ? new[] { 424f } : new[] { 206f });
				break;
			default:
				Counted(p, seed);
				break;
		}
	}

	/// <summary>Parts that the game counts itself.</summary>
	private static void Counted(LoreData.Part p, int seed)
	{
		var me = Main.LocalPlayer;
		string Pct1(float f) => (f > 0 ? "+" : f < 0 ? "−" : "") + MathF.Round(Math.Abs(f) * 100).ToString("0") + "%";
		string Num(float f) => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', FargoGuide.Russian ? ',' : '.');
		switch (p.k)
		{
			case "shimmer":
			{
				var l = Turns(p.d);
				if (l.Count > 0)
					Parts(p, l, q => w => new WorldChains(q, seed, w, p.d is "ore" or "gem" ? 38 : 36), 424f);
				break;
			}
			case "findshimmer":
			{
				// where the world puts the lake: at the edge away from the Dungeon, within a tenth of its width, from the lower half of the Underground to two thirds of the way to the Underworld
				bool right = Main.dungeonX < Main.maxTilesX / 2;
				int near = 200, far = (int)(Main.maxTilesX * .11f), middle = (near + far) / 2, mid = Main.maxTilesX / 2;
				double top = (Main.worldSurface + Main.rockLayer) / 2 + 20, low = Math.Min((2d * (Main.maxTilesY - 250) + Main.rockLayer) / 3, Main.maxTilesY - 460);
				int Feet(double y) => (int)Math.Round((y - Main.worldSurface) * 2 / 50) * 50;
				string side = FargoGuide.T(right ? "ShimRight" : "ShimLeft");
				Under(p, w => new TextBlock(FargoGuide.T("ShimHere", side, near, far, middle), .92f, Book.Ink, w), 262, 300, 424);
				Place(w => new TextBlock(FargoGuide.T("ShimMeters", FargoGuide.T(right ? "ShimEast" : "ShimWest"), (mid - far) * 2, (mid - near) * 2, Feet(top), Feet(low)), .92f, Book.Accent, w), 262, 300, 424);
				if (p.plan != null)
					Place(w => new Blueprint(right ? p.plan : p.plan.Mirror(), (p.l ?? new string[0][]).ToList(), w, 300), 424f);
				break;
			}
			case "shimmerbeasts":
			{
				var rows = Enumerable.Range(1, NPCLoader.NPCCount - 1).Where(n => NPCID.Sets.ShimmerTransformToNPC[n] > 0 && Lang.GetNPCNameValue(n).Length > 0).GroupBy(n => Lang.GetNPCNameValue(NPCID.Sets.ShimmerTransformToNPC[n]))
					.Select(g => (g.Key, g.DistinctBy(Lang.GetNPCNameValue).OrderBy(n => n).Take(14).Select(n => (-n, (string)null)).Prepend((-NPCID.Sets.ShimmerTransformToNPC[g.First()], FargoGuide.T("LoreResult"))).ToList())).ToList();
				if (rows.Count > 0)
					Parts(p, rows, l => w => new WorldLanes(l, seed, w, 34, 104), 424f);
				break;
			}
			case "shimmertown":
			{
				var l = Enumerable.Range(1, NPCLoader.NPCCount - 1).Where(n => NPCID.Sets.ShimmerTownTransform[n] && n != NPCID.OldMan && n != NPCID.TravellingMerchant && n != NPCID.SkeletonMerchant).Select(n => (-n, (string)null)).ToList();
				Under(p, w => new WorldLanes(new[] { ("", l) }, seed, w, 40, 0), 424f);
				break;
			}
			case "modifiers":
				Modifiers(p, seed);
				break;
			case "quests":
			{
				int today = Main.anglerQuest >= 0 && Main.anglerQuest < Main.anglerQuestItemNetIDs.Length ? Main.anglerQuestItemNetIDs[Main.anglerQuest] : 0;
				Parts(p, p.r.Select(r => (Wild.Called(r.i) ?? LoreData.Say(r.t), Ids(r.it).Select(i => (i, i == today ? FargoGuide.T("LoreToday") : null)).ToList())).ToList(), l => w => new WorldLanes(l, seed, w, 36, 150), 424f);
				break;
			}
			case "questtoday":
			{
				if (Main.anglerQuest < 0 || Main.anglerQuest >= Main.anglerQuestItemNetIDs.Length)
					break;
				int fish = Main.anglerQuestItemNetIDs[Main.anglerQuest];
				string said = Language.GetTextValue("AnglerQuestText.Quest_" + ItemID.Search.GetName(fish));
				// only the last words tell the place
				string where = said.LastIndexOf('(') is > 0 and var at ? said[(at + 1)..].TrimEnd(')', ' ') : "";
				Under(p, w => new Pile(new Block[] { new WorldEntry(fish, where.Length > 0 ? where + "." : null, seed, w, 54), new TextBlock(FargoGuide.T(Main.anglerQuestFinished ? "LoreQuestDone" : "LoreQuestNow", me.anglerQuestsFinished), .84f, Book.Faded, w) }), 206, 230, 262);
				break;
			}
			case "rods":
			{
				var l = ContentSamples.ItemsByType.Values.Where(i => i.fishingPole > 0 && !ItemID.Sets.Deprecated[i.type]).OrderBy(i => i.fishingPole).ToList();
				Parts(p, l.Select(i => (i.type, new[] { i.Name, i.fishingPole + "%" })).ToList(), q => w => new WorldTable(p.l.Select(LoreData.Say).ToArray(), new[] { 3f, 1 }, q, seed, w), 206);
				break;
			}
			case "bait":
			{
				// two lures of Deviantt only call monsters during a Blood Moon, nothing else bites on them
				var l = ContentSamples.ItemsByType.Values.Where(i => i.bait is > 0 and < 100 && !ItemID.Sets.Deprecated[i.type] && i.ModItem?.Name is not ("HemoclawCrab" or "SuspiciousLookingLure")).OrderByDescending(i => i.bait).GroupBy(i => i.bait / 10 * 10).Select(g => (g.Min(i => i.bait) is var lo && g.Max(i => i.bait) is var hi && lo == hi ? FargoGuide.T("LoreBait1", hi) : FargoGuide.T("LoreBait", lo, hi), g.Take(14).Select(i => (i.type, i.bait + "%")).ToList())).ToList();
				Parts(p, l, q => w => new WorldLanes(q, seed, w, 34, 92), 424f);
				break;
			}
			case "crates":
			{
				var rows = new List<(string, List<(int, string)>)>();
				foreach (var r in p.r)
				{
					var box = Ids(r.it);
					var best = box.SelectMany(Progress.Inside).Where(d => ContentSamples.ItemsByType[d.Type] is var i && (i.damage > 0 && i.ammo == 0 || i.accessory || i.fishingPole > 0 || i.mountType >= 0 || i.createTile > 0 && d.Rate < .02f && !TileID.Sets.Ore[i.createTile] && i.createTile != TileID.MetalBars || i.createTile < 0 && Progress.Inside(i.type).Count > 0)).DistinctBy(d => d.Type).OrderByDescending(d => d.Rate).Take(5);
					rows.Add((Wild.Called(r.i) ?? LoreData.Say(r.t), box.Select(t => (t, (string)null)).Concat(best.Select(d => (d.Type, Pct(d.Rate)))).ToList()));
				}
				Parts(p, rows, l => w => new WorldLanes(l, seed, w, 34, 128), 424f);
				break;
			}
			case "moon":
			{
				var l = new List<(string, string, List<(int, string)>)>();
				string[] names = { "FullMoon", "WaningGibbous", "ThirdQuarter", "WaningCrescent", "NewMoon", "WaxingCrescent", "FirstQuarter", "WaxingGibbous" };
				float[] fish = { .10f, .05f, 0, -.05f, -.10f, -.05f, 0, .05f };
				for (int i = 0; i < 8; i++)
				{
					string note = fish[i] == 0 ? "" : FargoGuide.T("LoreMoonFish", Pct1(fish[i]));
					if (i == 0)
						note += (note.Length > 0 ? " " : "") + FargoGuide.T("LoreMoonFull");
					if (i == 4)
						note += (note.Length > 0 ? " " : "") + FargoGuide.T("LoreMoonNew");
					l.Add((Language.GetTextValue("GameUI." + names[i]), note, MoonGoods(i)));
				}
				for (int i = 0; i < 8; i += 4)
				{
					int from = i;
					Func<float, Block> make = w => new WorldMoon(l.GetRange(from, 4), from, Main.moonPhase, seed, w);
					Under(LoreData.Say(p.h), i > 0 ? After(p, make) : make, 424f);
				}
				break;
			}
			case "goods":
			{
				var l = Goods(p.d.Split(','));
				if (l.Count > 0)
					Heap(l.Take(24).Select(q => (new[] { q.item }, FargoGuide.T("LoreSells", Lang.GetNPCNameValue(q.npc)))).ToList(), 44, "=" + LoreData.Say(p.h));
				break;
			}
			case "modes":
			{
				string X(float f) => "×" + Num(f);
				var modes = new[] { (GameModeData.NormalMode, 1f, 1f, 0), (GameModeData.CreativeMode, 1f, 1f, 0), (GameModeData.ExpertMode, 1f, 1f, 1), (GameModeData.MasterMode, 1f, 1f, 2), (GameModeData.ExpertMode, 1f, 1.3f, 3), (GameModeData.MasterMode, .9f, 1.3f, 3) };
				var rows = modes.Select((m, i) => (0, new[] { FargoGuide.T("LoreMode" + i), X(m.Item1.EnemyMaxLifeMultiplier), X(m.Item1.EnemyDamageMultiplier * m.Item2), X(m.Item1.DebuffTimeMultiplier), X(m.Item1.EnemyMoneyDropMultiplier * m.Item3), FargoGuide.T("LoreModeLoot" + m.Item4) })).ToList();
				int now = Progress.Eternity ? Main.masterMode ? 5 : 4 : Main.GameModeInfo.IsJourneyMode ? 1 : Main.masterMode ? 3 : Main.expertMode ? 2 : 0;
				Under(p, w => new WorldTable(new[] { "", FargoGuide.T("LoreModeLife"), FargoGuide.T("LoreModeDamage"), FargoGuide.T("LoreModeDebuff"), FargoGuide.T("LoreModeMoney"), FargoGuide.T("LoreModeLoot") }, new[] { 1.35f, 1, .81f, 1.11f, .95f, 1.2f }, rows, seed, w, -1, now), 432f);
				break;
			}
			case "lucknow":
			{
				var l = new List<(string, string)> { (FargoGuide.T("LoreLuckAll"), Num(me.luck)) };
				if (me.luckPotion > 0) l.Add((FargoGuide.T("LoreLuckPotion"), "+" + Num(me.luckPotion * .1f)));
				if (me.torchLuck > 0) l.Add((FargoGuide.T("LoreLuckTorch"), "+" + Num(me.torchLuck * .2f)));
				if (me.coinLuck > 0) l.Add((FargoGuide.T("LoreLuckCoin"), FargoGuide.T("LoreYes")));
				if (me.ladyBugLuckTimeLeft != 0) l.Add((FargoGuide.T("LoreLuckBug"), me.ladyBugLuckTimeLeft > 0 ? "+" : "−"));
				if (me.HasGardenGnomeNearby) l.Add((FargoGuide.T("LoreLuckGnome"), "+" + Num(.2f)));
				Under(p, w => new WorldLedger(l, seed, w), 200, 222);
				break;
			}
			case "spreadnow":
				Under(p, w => new WorldLedger(new[] { (Wild.Called("TheHallow"), WorldGen.tGood + "%"), (Wild.Called("TheCorruption"), WorldGen.tEvil + "%"), (Wild.Called("Crimson"), WorldGen.tBlood + "%") }, seed, w), 200, 222);
				break;
			case "ditch":
				Under(p, w => new WorldDitch(p.l.Select(LoreData.Say).ToList(), w), 430f);
				break;
			case "circuit":
				Under(p, w => new WorldCircuit(p.l.Select(LoreData.Say).ToList(), w), 424f);
				break;
		}
	}

	// ---------- Shimmer ----------
	/// <summary>Rows of things that turn into each other, every row from its first thing on.</summary>
	private static List<(List<int> ids, bool ring)> Turns(string kind) => turns.TryGetValue(kind, out var t) ? t : turns[kind] = Follow(kind);
	private static readonly Dictionary<string, List<(List<int> ids, bool ring)>> turns = new();
	private static List<(List<int> ids, bool ring)> Follow(string kind)
	{
		bool Gear(Item i) => !Vanity(i) && (i.damage > 0 || i.accessory || i.defense > 0);
		bool Vanity(Item i) => i.damage <= 0 && !i.accessory && (i.headSlot >= 0 || i.bodySlot >= 0 || i.legSlot >= 0);
		bool Gem(Item i) => i.type is >= ItemID.Sapphire and <= ItemID.Diamond;
		bool Ore(Item i) => i.createTile >= 0 && TileID.Sets.Ore[i.createTile] || i.type is ItemID.StoneBlock or ItemID.LunarOre;
		bool Key(Item i) => ContentSamples.ItemsByType[ItemID.Sets.ShimmerTransformToItem[i.type]].createTile is >= 0 and var t && TileID.Sets.IsAContainer[t];
		bool Fits(Item i) => kind switch
		{
			"weapon" => Gear(i) && i.damage > 0,
			"acc" => Gear(i) && i.accessory && i.damage <= 0 && !ItemID.Sets.IsFood[i.type] && i.createTile != TileID.MusicBoxes,
			"armor" => !Gem(i) && !i.accessory && (Vanity(i) || i.defense > 0),
			"ore" => Ore(i),
			"gem" => Gem(i),
			"key" => Key(i),
			"crate" => ItemID.Sets.IsFishingCrate[i.type],
			_ => false,
		};
		var next = new Dictionary<int, int>();
		foreach (var i in ContentSamples.ItemsByType.Values)
			if (i.type > 0 && ItemID.Sets.ShimmerTransformToItem[i.type] is > 0 and var to && to != i.type && to != ItemID.MusicBox && Fits(i))
				next[i.type] = to;
		var targets = next.Values.ToHashSet();
		var res = new List<(List<int>, bool)>();
		var used = new HashSet<int>();
		foreach (int start in next.Keys.Where(k => !targets.Contains(k)).Concat(next.Keys).ToList())
		{
			if (used.Contains(start))
				continue;
			var row = new List<int>();
			int at = start;
			while (next.ContainsKey(at) && used.Add(at) && row.Count < 24)
			{
				row.Add(at);
				at = next[at];
			}
			bool ring = at == start;
			if (!ring)
				row.Add(at);
			res.Add((row, ring));
		}
		return res.OrderByDescending(r => r.Item1.Count).ToList();
	}

	// ---------- modifiers ----------
	private static MethodInfo prefix;
	private record struct Mod3(int id, string name, float damage, float speed, int crit, float push, float size, float shot, float mana)
	{
		/// <summary>How much more damage it gives, about.</summary>
		public float Worth => damage / speed * (1 + crit / 100f) * (1 + (push - 1) * .1f) * (1 + (size - 1) * .3f);
	}
	private static Mod3? Stats(int id)
	{
		prefix ??= typeof(Item).GetMethod("TryGetPrefixStatMultipliersForItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
		if (prefix == null)
			return null;
		var a = new object[] { id, 1f, 1f, 1f, 1f, 1f, 1f, 0 };
		prefix.Invoke(new Item(ItemID.WaterBolt), a);
		return new Mod3(id, Lang.prefix[id].Value, (float)a[1], (float)a[3], (int)a[7], (float)a[2], (float)a[4], (float)a[5], (float)a[6]);
	}

	private static void Modifiers(LoreData.Part p, int seed)
	{
		string Pc(float f, bool less = false) => Math.Abs(f - 1) < .004f ? "" : ((less ? 1 - f : f - 1) > 0 ? "+" : "−") + MathF.Round(Math.Abs(f - 1) * 100) + "%";
		if (p.d == "acc")
		{
			// what the accessory modifiers give is written in the code of the game and of Fargo, not in numbers of an item
			var l = p.r.Select(r => (0, r.c.Select(c => LoreData.Say(c)).ToArray())).ToList();
			Parts(p, l, q => w => new WorldTable(p.l.Select(LoreData.Say).ToArray(), p.w ?? new[] { 1.7f, 1.2f, 1.6f }, q, seed, w), 424f);
			return;
		}
		var common = Item.GetVanillaPrefixes(PrefixCategory.AnyWeapon).ToHashSet();
		var ids = p.d switch { "melee" => Item.GetVanillaPrefixes(PrefixCategory.Melee).Where(i => i is <= PrefixID.Light or PrefixID.Legendary), "ranged" => Item.GetVanillaPrefixes(PrefixCategory.Ranged).Where(i => i is >= PrefixID.Sighted and <= PrefixID.Powerful or PrefixID.Frenzying or PrefixID.Unreal), "magic" => Item.GetVanillaPrefixes(PrefixCategory.Magic).Where(i => i is >= PrefixID.Mystic and <= PrefixID.Furious or PrefixID.Manic or PrefixID.Mythical), _ => Item.GetVanillaPrefixes(PrefixCategory.Magic).Where(i => common.Contains(i) || i is >= PrefixID.Quick and <= PrefixID.Nasty).Concat(common) };
		var all = ids.Distinct().Select(Stats).Where(q => q != null).Select(q => q.Value).OrderByDescending(q => q.Worth).ToList();
		var good = all.Where(q => q.Worth > 1.004f).Take(11).ToList();
		string extra = p.d switch { "melee" => "LoreModSize", "ranged" => "LoreModShot", "magic" => "LoreModMana", _ => "LoreModPush" };
		var rows = good.Select(q => (0, new[] { q.name, Pc(q.damage), Pc(q.speed, true), q.crit > 0 ? "+" + q.crit + "%" : "", p.d switch { "melee" => Pc(q.size), "ranged" => Pc(q.shot), "magic" => Pc(q.mana), _ => Pc(q.push) } }));
		var bad = all.Where(q => q.Worth <= 1.004f).Select(q => q.name).Distinct().Except(good.Select(q => q.name)).ToList();
		Under(p, w => new Pile(new Block[] { new WorldTable(new[] { "", FargoGuide.T("LoreModDamage"), FargoGuide.T("LoreModSpeed"), FargoGuide.T("LoreModCrit"), FargoGuide.T(extra) }, new[] { 1.6f, 1, 1, .8f, 1.1f }, rows, seed, w), new TextBlock(FargoGuide.T("LoreModBad", string.Join(", ", bad)), .82f, Book.Faded, w) }, 8), 340, 380, 424);
	}

	// ---------- shops ----------
	private static List<Condition> moons;
	/// <summary>Goods that depend on the phase of the moon and are sold on this night.</summary>
	private static List<(int, string)> MoonGoods(int phase) => (moonGoods[phase] ??= Night(phase)).Select(q => (q.item, FargoGuide.T("LoreSells", Lang.GetNPCNameValue(q.npc)))).ToList();
	private static readonly List<(int item, int npc)>[] moonGoods = new List<(int, int)>[8];
	private static List<(int item, int npc)> Night(int phase)
	{
		moons ??= typeof(Condition).GetFields(BindingFlags.Static | BindingFlags.Public).Where(f => f.Name.StartsWith("Moon") && f.Name != "MoonLordDowned" && f.FieldType == typeof(Condition)).Select(f => (Condition)f.GetValue(null)).ToList();
		int real = Main.moonPhase;
		var res = new List<(int item, int npc)>();
		try
		{
			Main.moonPhase = phase;
			foreach (var s in NPCShopDatabase.AllShops)
				foreach (var e in s.ActiveEntries)
					if (e.Conditions.Where(moons.Contains).ToList() is { Count: > 0 } c && c.All(q => q.Predicate()) && ContentSamples.ItemsByType[e.Item.type] is var i && res.All(r => r.item != i.type))
						res.Add((i.type, s.NpcType));
		}
		finally { Main.moonPhase = real; }
		// useful things first, clothes and paintings after them
		return res.OrderByDescending(r => ContentSamples.ItemsByType[r.item] is var i && (i.damage > 0 || i.accessory || i.healLife > 0 || i.pick > 0)).Take(10).ToList();
	}

	/// <summary>Goods with one of these conditions, named as in the class Condition of tModLoader.</summary>
	private static List<(int item, int npc)> Goods(string[] fields)
	{
		var need = fields.Select(f => typeof(Condition).GetField(f, BindingFlags.Static | BindingFlags.Public)?.GetValue(null) as Condition).Where(c => c != null).ToList();
		return NPCShopDatabase.AllShops.SelectMany(s => s.ActiveEntries.Where(e => e.Conditions.Any(need.Contains)).Select(e => (e.Item.type, s.NpcType))).DistinctBy(q => q.type).ToList();
	}
}

/// <summary>Plan of a ditch that stops the infection: real blocks, sizes in ink.</summary>
internal class WorldDitch : Block
{
	private readonly List<string> l;
	private static float C => 16 * Book.Whole(1);
	public WorldDitch(List<string> l, float w) { this.l = l; W = w; H = 196; }
	public override void Draw(float x, float y)
	{
		int n = (int)(W / C), cut = 6, a = (n - cut) / 2;
		float top = y + 62;
		for (int j = 0; j < 6; j++)
			for (int i = 0; i < n; i++)
			{
				if (i >= a && i < a + cut)
					continue;
				bool evil = i < a;
				Book.Cell(j == 0 ? evil ? TileID.CorruptGrass : TileID.Grass : j < 3 ? TileID.Dirt : evil ? TileID.Ebonstone : TileID.Stone, 18, j == 0 ? 0 : 18, x + i * C, top + j * C, C);
			}
		// the reach of an infected block
		for (int i = 0; i < 3; i++)
			Book.Arrow(x + (a - .3f) * C, top + (1.2f + i * 1.7f) * C, x + (a + 3) * C, top + (1.2f + i * 1.7f) * C, .12f, new Color(120, 60, 160), 1.8f, i);
		Book.Over(() =>
		{
			Book.Arrow(x + (a + cut / 2f) * C, top - 10, x + a * C + 1, top - 10, 0, Book.Red, 1.7f, 1);
			Book.Arrow(x + (a + cut / 2f) * C, top - 10, x + (a + cut) * C - 1, top - 10, 0, Book.Red, 1.7f, 2);
			Book.Text(l[0], x + (a + cut / 2f) * C - Book.Width(l[0], .88f) / 2, top - 34, .88f, Book.Red);
		});
		Book.Text(l[1], x + 6, y + 4, .86f, Book.Accent);
		Book.Text(l[2], x + W - Book.Width(l[2], .86f) - 6, y + 4, .86f, Book.Accent);
		Book.Thing(ItemID.Sunflower, x + (a + cut + 3) * C, top - 40, 40, 40, sit: true);
		var t = Fit(l[3], W - 12, .84f);
		Text(t, x + 6, top + 6 * C + 6, .84f, 19, Book.Ink);
	}
}

/// <summary>The simplest circuit: something to press, a wire, something that works.</summary>
internal class WorldCircuit : Block
{
	private readonly List<string> l;
	public WorldCircuit(List<string> l, float w) { this.l = l; W = w; H = 78 + l.Max(q => Fit(q, 132, .84f).Count) * 19; }
	public override void Draw(float x, float y)
	{
		float[] at = { 8, W / 2 - 26, W - 62 };
		int[][] things = { new[] { (int)ItemID.Lever, ItemID.Switch, ItemID.RedPressurePlate, ItemID.Timer1Second }, new[] { (int)ItemID.WireBulb }, new[] { (int)ItemID.Teleporter, ItemID.HeartStatue, ItemID.DartTrap, ItemID.InletPump } };
		var c = new Color(196, 44, 40);
		foreach (var (a, b) in new[] { (0, 1), (1, 2) })
		{
			var p = new List<Vector2>();
			for (int i = 0; i <= 10; i++)
				p.Add(new Vector2(MathHelper.Lerp(x + at[a] + 56, x + at[b] - 4, i / 10f), y + 34 + (i % 5 < 3 ? 0 : 9)));
			Book.Line(p, c, 3, a, .4f);
		}
		for (int i = 0; i < 3; i++)
		{
			Book.Ring(x + at[i] - 3, y + 5, 58, 58, Book.Accent, 1.7f, i);
			Book.Thing(things[i], x + at[i] + 2, y + 10, 48, 48);
			var t = Fit(l[i], 132, .84f);
			// the whole caption moves away from the edge, its lines stay in the middle of each other
			float wide = t.Max(q => Book.Width(q, .84f)), from = Math.Clamp(at[i] + 26 - wide / 2, 0, W - wide);
			for (int n = 0; n < t.Count; n++)
				Book.Text(t[n], x + from + (wide - Book.Width(t[n], .84f)) / 2, y + 68 + n * 19, .84f, Book.Ink);
		}
	}
}
