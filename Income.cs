using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FargoGuide;

/// <summary>What one boss brings in copper, and what its summon costs at the Mutant.</summary>
internal class Purse { public string k, n; public long sum, cost; }

/// <summary>Bosses in order of the money they bring: a bar of pen strokes, its red part is eaten by the summon.</summary>
internal class Income : Block
{
	private readonly List<(int npc, int chapter, string name, float s, Purse p)> l = new();
	private readonly double most;
	private const float Row = 33, Box = 30;
	private readonly List<string> say;
	public override IEnumerable<int> Things => l.Select(q => -q.npc);
	public override Vector2? Seat(int id) => null;

	public Income(List<Purse> all, float w)
	{
		W = w;
		foreach (var p in all)
		{
			int npc = int.TryParse(p.n, out int t) ? t : Terraria.ModLoader.ModContent.TryFind(p.n, out Terraria.ModLoader.ModNPC m) ? m.Type : 0;
			if (npc == 0)
				continue;
			int at = GuideData.Chapters.FindIndex(c => c.k == p.k);
			string name = Main(at, npc) ? GuideData.Chapters[at].Name : Lang.GetNPCNameValue(npc);
			l.Add((npc, at, name, Math.Min(.92f, .92f * 176 / Math.Max(1, Book.Width(name, .92f))), p));
		}
		most = l.Count == 0 ? 1 : l.Max(q => (double)q.p.sum);
		say = Fit(FargoGuide.T("IncomeText"), w - 6, .80f);
		H = l.Count * Row + 4 + say.Count * 18;
	}

	/// <summary>The boss the chapter is about, not one of its helpers or one of several champions.</summary>
	private static bool Main(int chapter, int npc) => chapter >= 0 && GuideData.Chapters[chapter] is { ev: 0, k: not "champ" } c && c.b.All(b => !b.Mini || b.Type != npc);

	/// <summary>Sum in the largest coin that fits, with the picture of that coin.</summary>
	private static float Coins(long copper, float x, float y, float s, Color c)
	{
		bool much = copper >= 1_000_000;
		double v = copper / (much ? 1_000_000d : 10_000d);
		string t = v.ToString(much && v < 100 ? "0.#" : "0");
		Book.Text(t, x, y, s, c);
		float w = Book.Width(t, s);
		Book.Pixels(Measure.Ready(Terraria.GameContent.TextureAssets.Item[much ? ItemID.PlatinumCoin : ItemID.GoldCoin]), Terraria.Main.itemAnimations[much ? ItemID.PlatinumCoin : ItemID.GoldCoin]?.GetFrame(Terraria.GameContent.TextureAssets.Item[much ? ItemID.PlatinumCoin : ItemID.GoldCoin].Value), x + w + 10, y + 10, 15, 15);
		return w + 20;
	}

	public override void Draw(float x, float y)
	{
		const float From = 232;
		float room = W - From - 62;
		for (int i = 0; i < l.Count; i++)
		{
			var (npc, chapter, name, s, p) = l[i];
			float ry = y + i * Row;
			if (Main(chapter, npc))
				Book.Icon(chapter, x + Box / 2, ry + Box / 2, Box);
			else
				Book.Mob(npc, x, ry, Box, Box, link: false);
			bool on = chapter >= 0 && Progress.Unlocked(chapter) && Book.In(x - 2, ry - 1, From - 4, Row - 2);
			Book.Text(name, x + Box + 10, ry + 5, s, on ? Book.Red : Book.Ink);
			if (on)
			{
				Book.Under(x + Box + 10, ry + 25, Book.Width(name, s), Book.Red, 1.7f, i);
				Book.LeadTo(chapter, name);
			}
			float full = (float)(p.sum / most) * room, eaten = Math.Min(full, (float)(p.cost / most) * room);
			full = Math.Max(4, full);
			Book.Frame(x + From, ry + 9, full, 13, Book.Ink * .75f, 1.2f, npc % 97);
			for (float q = 4; q < full - 1; q += 4.5f)
				Book.Line(new[] { new Vector2(x + From + q, ry + 20.5f), new Vector2(x + From + Math.Min(q + 4, full), ry + 11) }, q < eaten ? Book.Red : new Color(176, 124, 10), 1.6f, (int)q + i, .2f);
			Coins(p.sum, x + From + full + 7, ry + 5, .84f, Book.Ink);
		}
		Text(say, x + 4, y + l.Count * Row + 3, .80f, 18, Book.Faded);
	}
}
