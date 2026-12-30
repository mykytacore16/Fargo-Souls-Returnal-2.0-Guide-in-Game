using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>What Eternity Mode makes of an ordinary creature, written by hand after the code of the mod.</summary>
internal class Menace
{
	/// <summary>e: what is different in Eternity Mode, t: how to beat it, both in Russian and English.</summary>
	public string[] e, t;
	/// <summary>Effects it puts on you: number or name of the effect, then the chance and the time in both languages.</summary>
	public JsonElement[][] d;

	private static Dictionary<int, Menace> all;
	private static Dictionary<string, Menace> named;

	/// <summary>Creatures that share a name are the same creature in another size or colour.</summary>
	public static Menace Of(int npc)
	{
		if (all == null)
			Load(ModContent.GetInstance<FargoGuide>());
		return all.TryGetValue(npc, out var m) ? m : named.GetValueOrDefault(Lang.GetNPCNameValue(npc));
	}

	private static void Load(Mod mod)
	{
		all = new();
		named = new();
		if (!mod.FileExists("Assets/foes.json"))
			return;
		foreach (var (id, m) in JsonSerializer.Deserialize<Dictionary<string, Menace>>(mod.GetFileBytes("Assets/foes.json"), new JsonSerializerOptions { IncludeFields = true }))
		{
			int npc = int.TryParse(id, out int n) ? n : ModContent.TryFind(id, out ModNPC q) ? q.Type : 0;
			// some creatures of the game have a negative number, the book shows them on the page of their kind
			if (npc < 0)
				npc = NPCID.FromNetId(npc);
			if (npc <= 0 || npc >= NPCLoader.NPCCount)
				continue;
			all.TryAdd(npc, m);
			named.TryAdd(Lang.GetNPCNameValue(npc), m);
		}
	}

	private static int Buff(JsonElement e) => e.ValueKind == JsonValueKind.Number ? e.GetInt32() : e.ValueKind != JsonValueKind.String ? 0 : int.TryParse(e.GetString(), out int n) ? n : ModContent.TryFind(e.GetString(), out ModBuff b) ? b.Type : 0;

	/// <summary>The effects with a word about each. When a creature gives one effect in several ways, they stand together.</summary>
	public IEnumerable<(int buff, string note)> Harm()
	{
		static string Word(JsonElement[] q) => (q.Length > 2 ? q[FargoGuide.Russian ? 1 : 2] : q[^1]).GetString();
		// "In Eternity" is said once for all the ways that follow
		static string Next(string s, string before) => Regex.Replace(s, before.StartsWith("В Вечности: ") || before.StartsWith("In Eternity: ") ? "^(В Вечности|In Eternity): " : "^$", "") is { Length: > 1 } t ? t[..1].ToLower() + t[1..] : s;
		foreach (var g in (d ?? Array.Empty<JsonElement[]>()).Where(q => q.Length > 1).GroupBy(q => Buff(q[0])))
			if (g.Key > 0 && g.Key < BuffLoader.BuffCount)
				yield return (g.Key, string.Join("; ", g.Select((q, i) => i == 0 ? Word(q) : Next(Word(q), Word(g.ElementAt(i - 1))))).Replace("В Вечности: касание,", "В Вечности от касания,").Replace("In Eternity: touch,", "In Eternity by touch,"));
	}
}

internal static partial class Pages
{
	static partial void BeastFargo(int npc)
	{
		if (Menace.Of(npc) is not { } m)
			return;
		if (m.e is { Length: 2 } && m.e[0].Length > 0)
		{
			int seed = note++;
			// the title already says when
			string text = Regex.Replace(Lesson.In(m.e), "^(В Вечности|В режиме Вечность|In Eternity Mode|In Eternity),? ", "");
			text = char.ToUpper(text[0]) + text[1..];
			Head("InEternity", w => new Phrase(text, seed, w, symbol: "EModeIcon", scale: .90f), 206, 236, 270, 320, 424);
		}
		var harm = m.Harm().Take(8).ToList();
		if (harm.Count > 0)
		{
			int seed = note;
			note += harm.Count;
			Head("FargoHarm", w => harm.Count < 4 ? new Pile(harm.Select((q, i) => (Block)new BuffWay(q.buff, q.note, seed + i, w)), 7) : new Grid(harm.Select((q, i) => (Func<float, Block>)(z => new BuffWay(q.buff, q.note, seed + i, z))), w), harm.Count < 4 ? new[] { 200f, 224, 260 } : new[] { 206f, 424 });
		}
		if (m.t is { Length: 2 } && m.t[0].Length > 0)
			Place(w => new Note(FargoGuide.T("FargoBeat") + ". " + Lesson.In(m.t), w), 224, 260, 300, 340, 400);
	}
}
