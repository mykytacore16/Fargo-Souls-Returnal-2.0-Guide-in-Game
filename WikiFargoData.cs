using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// What the two Fargo mods know about a thing. They are asked while the game runs, so the book stays right after an update of them.
/// A part of them that has changed its name is simply left out of the article, it never stops the book.
/// </summary>
internal static class Fargo
{
	private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
	private static readonly Dictionary<string, Type> types = new();
	private static readonly HashSet<string> broken = new();

	private static Type Kind(string mod, string name)
	{
		if (!types.TryGetValue(name, out var t))
			types[name] = t = ModLoader.TryGetMod(mod, out var m) ? m.Code.GetType(name) : null;
		return t;
	}
	private static Type Souls(string name) => Kind("FargowiltasSouls", "FargowiltasSouls." + name);
	private static Type Mutant(string name) => Kind("Fargowiltas", "Fargowiltas." + name);

	/// <summary>Value of a field or a property, also of an inherited or a hidden one.</summary>
	private static object Get(Type t, string name, object o = null)
	{
		for (; t != null; t = t.BaseType)
		{
			if (t.GetField(name, Any | BindingFlags.DeclaredOnly) is { } f)
				return f.GetValue(o);
			if (t.GetProperty(name, Any | BindingFlags.DeclaredOnly) is { } p)
				return p.GetValue(o);
		}
		return null;
	}

	/// <summary>An answer of another mod, or the given one when it can not be asked. Every trouble is written to the log once.</summary>
	private static T Ask<T>(string what, Func<T> f, T other = default)
	{
		try
		{
			return f();
		}
		catch (Exception e)
		{
			if (broken.Add(what))
				ModContent.GetInstance<FargoGuide>().Logger.Warn("Fargo, " + what + ": " + (e.InnerException ?? e).Message);
			return other;
		}
	}

	private static bool Setting(string name) => Ask("setting " + name, () => Mutant("Common.Configs.FargoServerConfig") is { } t && Get(t, name, Get(t, "Instance")) is true);
	private static object Raw(string name) => Mutant("Common.Configs.FargoServerConfig") is { } t ? Get(t, name, Get(t, "Instance")) : null;

	/// <summary>Small picture that the mods put before their hints.</summary>
	public static Texture2D Symbol(string name)
	{
		foreach (string at in new[] { "Fargowiltas/Assets/Symbols/", "FargowiltasSouls/Assets/Textures/Symbols/" })
			if (ModContent.RequestIfExists<Texture2D>(at + name, out var t, AssetRequestMode.ImmediateLoad))
				return t.Value;
		return null;
	}

	// ---------- texts with pictures ----------
	private static readonly Regex colour = new(@"\[c/[0-9A-Fa-f]+:((?:[^\[\]]|\[[^\]]*\])*)\]"), sign = new(@"\[i(?:/[^:\]]*)?:([^\]]+)\]");

	/// <summary>A line of the game as words and things: [i:Mod/Name] is a picture between the words.</summary>
	public static List<(int item, string text)> Split(string line)
	{
		for (int i = 0; i < 3; i++)
			line = colour.Replace(line, "$1");
		var l = new List<(int, string)>();
		int at = 0;
		void Words(string s)
		{
			s = Info.Clean(s);
			if (s.Length > 0)
				l.Add((0, s));
		}
		foreach (Match m in sign.Matches(line))
		{
			Words(line[at..m.Index]);
			at = m.Index + m.Length;
			string id = m.Groups[1].Value;
			int type = int.TryParse(id, out int n) ? n : id.Contains('/') ? GuideData.Item(id) : ItemID.Search.TryGetId(id, out n) ? n : 0;
			if (type > 0)
				l.Add((type, null));
		}
		Words(line[at..]);
		return l;
	}

	/// <summary>One part of a Force or a Soul: whose effect it is and the sentences about it. A title has no picture of its own.</summary>
	internal class Share
	{
		public int[] Who;
		public List<(int item, string text)> Text = new();
		public bool Title;
		/// <summary>The pictures stand between the words.</summary>
		public bool Mixed;
	}

	private static string Key(ModItem m, string end) => $"Mods.{m.Mod.Name}.Items.{m.Name}.{end}";
	private static string Own(int type, string end) => ItemLoader.GetItem(type) is { } m && Language.Exists(Key(m, end)) && Language.GetTextValue(Key(m, end)) is { Length: > 1 } s ? s : null;

	private static readonly Dictionary<(int, string), List<Share>> shares = new();
	/// <summary>What every part of a combined thing does, line by line. Empty for a thing whose text does not say it.</summary>
	public static List<Share> Shares(int type)
	{
		var key = (type, Language.ActiveCulture.Name);
		if (shares.TryGetValue(key, out var known))
			return known;
		var l = shares[key] = new();
		if (type < ItemID.Count || ItemLoader.GetItem(type) is not { } me || !me.Mod.Name.StartsWith("Fargowiltas"))
			return l;
		// the full list is shown by the game only while Shift is held
		IEnumerable<string> raw;
		if (Own(type, "RuminateTooltip") is { } full)
			raw = full.Split('\n');
		else
		{
			var tip = Lang.GetTooltip(type);
			raw = Enumerable.Range(0, tip.Lines).Select(tip.GetLine);
		}
		var lines = new List<string>();
		foreach (string q in raw.Where(q => q != null).Select(q => q.Trim()).Where(q => q.Length > 0))
		{
			// quotes are jokes, not explanations
			if (Regex.IsMatch(q, "^(«[^«»]*»|'.*'|\"[^\"]*\")$"))
				continue;
			if (lines.Count > 0 && lines[^1].TrimEnd(']').EndsWith(','))
				lines[^1] += " " + q;
			else
				lines.Add(q);
		}
		if (lines.Count(sign.IsMatch) < 2)
			return l;
		bool soul = me.Name.EndsWith("Soul");
		foreach (string line in lines)
		{
			var bits = Split(line);
			int n = bits.TakeWhile(b => b.item > 0).Count();
			if (n == bits.Count)
				continue;
			var who = bits.Take(n).Select(b => b.item).Distinct().ToArray();
			bool mixed = bits.Skip(n).Any(b => b.item > 0), title = bits[^1].text is { } s && s.EndsWith(':');
			var last = l.Count > 0 ? l[^1] : null;
			// a sentence without a picture goes on with the thought before it
			if (last is { Mixed: false, Title: false } && !mixed && !title && (n == 0 && last.Who.Length > 0 && !soul || n > 0 && last.Who.SequenceEqual(who)))
			{
				End(last.Text);
				last.Text.AddRange(bits.Skip(n));
				continue;
			}
			l.Add(new Share { Who = mixed || title ? Array.Empty<int>() : n > 0 ? who : new[] { type }, Text = mixed ? bits : bits.Skip(n).ToList(), Title = title, Mixed = mixed });
		}
		foreach (var q in l.Where(q => !q.Title))
			End(q.Text);
		return l;
	}

	/// <summary>A sentence ends with a dot.</summary>
	private static void End(List<(int item, string text)> t)
	{
		if (t.Count > 0 && t[^1].text is { Length: > 0 } s && s[^1] is not ('.' or '!' or '?' or ':'))
			t[^1] = (0, s.TrimEnd(',', ';') + ".");
	}
	public static string Dot(string s) => string.IsNullOrEmpty(s) || s[^1] is '.' or '!' or '?' ? s : s + ".";

	/// <summary>Is the whole text of this thing a list of its parts.</summary>
	public static bool Spelled(int type) => Shares(type).Count > 1;

	// ---------- enchantments ----------
	/// <summary>What the Wizard Enchantment makes of it.</summary>
	public static string Wizard(int type) => type < ItemID.Count ? null : Own(type, "WizardEffect") is { } s ? Dot(Info.Clean(s)) : null;

	private static Dictionary<int, int> force;
	/// <summary>The Force this enchantment is a part of, 0 if there is none.</summary>
	public static int ForceOf(int type)
	{
		force ??= Ask("forces", () =>
		{
			var d = new Dictionary<int, int>();
			foreach (DictionaryEntry e in (IDictionary)Get(Souls("Content.Items.Accessories.Forces.BaseForce"), "Enchants"))
				foreach (int t in (int[])e.Value)
					d.TryAdd(t, (int)e.Key);
			return d;
		}, new());
		return force.GetValueOrDefault(type);
	}

	// ---------- accessories ----------
	/// <summary>Damage of the effect with the bonuses of the player as they are now, or a part of the damage of the weapon in hand.</summary>
	public static (int damage, string cls, bool share)? Damage(int type)
	{
		if (ItemLoader.GetItem(type) is not { } m || Souls("Content.Items.SoulsItem")?.IsInstanceOfType(m) != true)
			return null;
		return Ask<(int, string, bool)?>("damage of " + m.Name, () =>
		{
			var a = new object[3];
			int v = (int)m.GetType().GetMethod("DamageTooltip", Any).Invoke(m, a);
			if (v <= 0)
				return null;
			var c = (DamageClass)a[0];
			string cls = c == null || c == DamageClass.Default ? null : c == DamageClass.Generic ? "any" : c == DamageClass.MagicSummonHybrid ? "both"
				: c.CountsAsClass(DamageClass.SummonMeleeSpeed) ? "whip" : c.CountsAsClass(DamageClass.Melee) ? "melee" : c.CountsAsClass(DamageClass.Ranged) ? "ranged"
				: c.CountsAsClass(DamageClass.Magic) ? "magic" : c.CountsAsClass(DamageClass.Summon) ? "summon" : "any";
			return (v, cls, a[2] != null);
		});
	}

	/// <summary>Name of an active skill, what it does, and the key it is on right now, if there is one.</summary>
	public static List<(string name, string text, string key)> Skills(int type)
	{
		var res = new List<(string, string, string)>();
		if (ItemLoader.GetItem(type) is not { } m || Souls("Content.Items.SoulsItem")?.IsInstanceOfType(m) != true)
			return res;
		return Ask("skills of " + m.Name, () =>
		{
			var player = ((IEnumerable)Get(typeof(Player), "modPlayers", Main.LocalPlayer)).Cast<ModPlayer>().FirstOrDefault(p => p.GetType().Name == "FargoSoulsPlayer");
			var bound = player == null ? null : Get(player.GetType(), "ActiveSkills", player) as Array;
			var keys = Get(Souls("FargowiltasSouls"), "ActiveSkillKeys") as Array;
			foreach (object e in (IEnumerable)Get(m.GetType(), "ActiveSkillTooltips", m))
			{
				int slot = bound == null ? -1 : Array.IndexOf(bound, e);
				string key = slot >= 0 && keys != null && slot < keys.Length ? KeyName(keys.GetValue(slot) as ModKeybind) : null;
				string text = (string)Get(e.GetType(), "ActiveSkillTooltip", e);
				res.Add((Info.Clean((string)Get(e.GetType(), "ActiveSkillDisplayName", e)), string.Join(" ", text.Split('\n').Select(q => q.Trim()).Where(q => q.Length > 0).Select(Dot)), key));
			}
			return res;
		}, res);
	}

	private static Dictionary<int, List<(string key, bool on)>> switches;
	/// <summary>Effects of this thing that can be switched off in the menu, and whether they are on at first.</summary>
	public static List<(string name, bool on)> Switches(int type)
	{
		switches ??= Ask("switches", () =>
		{
			var d = new Dictionary<int, List<(string, bool)>>();
			foreach (object e in (IEnumerable)Get(Souls("Core.AccessoryEffectSystem.AccessoryEffectLoader"), "AccessoryEffects"))
			{
				var t = e.GetType();
				if (Get(t, "ToggleHeader", e) is not { } head)
					continue;
				string key = $"Mods.{((Mod)Get(t, "Mod", e)).Name}.Toggler.{Get(t, "Name", e)}";
				foreach (int own in new[] { (int)Get(t, "ToggleItemType", e), (int)Get(head.GetType(), "Item", head) }.Where(q => q > 0).Distinct())
					(d.TryGetValue(own, out var l) ? l : d[own] = new()).Add((key, Get(t, "DefaultToggle", e) is true));
			}
			return d;
		}, new());
		return switches.TryGetValue(type, out var s) ? s.Where(q => Language.Exists(q.key)).Select(q => (Info.Clean(Language.GetTextValue(q.key)), q.on)).DistinctBy(q => q.Item1).ToList() : new();
	}

	/// <summary>Name of the key a command is on, null when it has none.</summary>
	internal static string KeyName(ModKeybind k)
	{
		if (k?.GetAssignedKeys(InputMode.Keyboard).FirstOrDefault() is not { Length: > 0 } s)
			return null;
		return s switch { "Mouse3" => FargoGuide.T("KeyWheel"), "OemPeriod" => ".", "OemComma" => ",", "OemMinus" => "-", "OemPlus" => "=", "OemTilde" => "~", "OemQuestion" => "/", "OemSemicolon" => ";", "OemQuotes" => "'", "OemOpenBrackets" => "[", "OemCloseBrackets" => "]", "OemPipe" => "\\", _ when s.StartsWith("Oem") => s[3..], _ when s.Length == 2 && s[0] == 'D' && char.IsDigit(s[1]) => s[1..], _ => s };
	}
	/// <summary>Key of the menu where active skills are given their keys, and of the menu that switches effects off.</summary>
	public static string SkillMenu => Ask("key", () => KeyName(Get(Souls("FargowiltasSouls"), "ActiveSkillMenuKey") as ModKeybind));
	public static string SwitchMenu => Ask("key", () => KeyName(Get(Souls("FargowiltasSouls"), "SoulToggleKey") as ModKeybind));

	// ---------- Eternity Mode ----------
	/// <summary>
	/// What Eternity Mode changes in a thing: better, worse or just different, by which rule, and the words of the mod.
	/// The mod answers only in a world that is in this mode, so its switch is turned for the length of the question and put back at once.
	/// </summary>
	public static List<(int dir, string rule, string text)> Changes(int type)
	{
		var res = new List<(int, string, string)>();
		if (Souls("Content.Items.EmodeItemBalance")?.GetMethod("BalanceTooltips", Any) is not { } ask || Souls("Core.ModeHandler")?.GetProperty("EternityMode", Any) is not { } mode)
			return res;
		var set = Souls("Core.ClientConfig");
		var hints = set?.GetField("ItemBalanceTooltip", Any);
		return Ask("balance", () =>
		{
			object was = mode.GetValue(null), config = Get(set, "Instance"), hint = hints?.GetValue(config);
			var a = new object[] { ContentSamples.ItemsByType[type].Clone(), new List<TooltipLine>() };
			try
			{
				mode.SetValue(null, true);
				hints?.SetValue(config, true);
				ask.Invoke(null, a);
			}
			finally
			{
				mode.SetValue(null, was);
				hints?.SetValue(config, hint);
			}
			foreach (var t in (List<TooltipLine>)a[1])
			{
				string word = new[] { "Nerf", "Buff", "Neutral", "None" }.FirstOrDefault(t.Name.StartsWith) ?? "";
				res.Add((word == "Nerf" ? -1 : word == "Buff" ? 1 : 0, t.Name[word.Length..], Dot(Info.Clean(t.Text))));
			}
			return res;
		}, res);
	}

	// ---------- Mutant's Mod ----------
	private static bool In(string set, int type) => Ask("set " + set, () => Get(Mutant("Common.Systems.Collections.FargoItemSets"), set) is bool[] b && type < b.Length && b[type]);

	/// <summary>How many of these potions work without end, 0 if these never do.</summary>
	public static int Endless(int type) => Ask("potions", () => Setting("PotionCooler") && ContentSamples.ItemsByType[type] is { maxStack: > 1 } i && Mutant("Content.Items.Misc.PotionCooler").GetMethod("CannotGoInPotionCooler", Any).Invoke(null, new object[] { i }) is false ? Convert.ToInt32(Raw("UnlimitedPotionBuffsAmount")) : 0);
	/// <summary>Ammo and thrown weapons of which a full stack is never used up.</summary>
	public static bool FullStack(int type) => ContentSamples.ItemsByType[type] is { consumable: true, maxStack: >= 3996 } i && (i.ammo != 0 ? Setting("UnlimitedAmmo") : i.damage > 0 && Setting("UnlimitedConsumableWeapons"));
	/// <summary>Effect that this station gives by itself to everyone near it, 0 if none.</summary>
	public static int Station(int type) => Ask("stations", () => Setting("PermanentStationsNearby") && Get(Mutant("Common.Systems.Collections.FargoItemSets"), "BuffStation") is int[] b && b[type] > 0 ? b[type] : 0);
	public static bool FromBank(int type) => Setting("PiggyBankAcc") && (In("IsInfoAccessory", type) || In("IsMechanicalAccessory", type));
	public static bool Copied(int type) => Ask("tree", () => Mutant("Content.Items.Tiles.EnchantedTreeTileEntity").GetMethod("IsItemDupable", Any).Invoke(null, new object[] { type }) is true);
	/// <summary>The tree also copies the things it is made of.</summary>
	public static bool PartsCopied(int type) => Ask("tree parts", () => Get(Mutant("Common.Systems.Collections.FargoItemSets"), "DuplicatableRecipes") is Dictionary<int, List<int>> d && d.TryGetValue(type, out var l) && l.Count > 0);
	public static bool Fountains => Setting("Fountains");
	public static bool Lures => Setting("ExtraLures");
	public static bool Townsfolk => Setting("CatchNPCs");
	public static bool TorchGod => Setting("TorchGodEX");
	public static int BedSpeed => Ask("bed", () => Convert.ToInt32(Raw("FasterBedSpeed")) / 5);
	/// <summary>Summons that turn the day into the night (1) or the night into the day (-1).</summary>
	public static int Hour(int type) => !Setting("EasySummons") ? 0 : type == ItemID.SolarTablet ? -1 : Ask("night", () => Get(Mutant("Content.Items.FargoGlobalItem"), "NightSettingSummons") is int[] l && l.Contains(type)) ? 1 : 0;

	private static Dictionary<int, List<(object biome, int stack, bool sure)>> gifts;
	/// <summary>In which Tree Treasures of the LumberJack it lies: the name of the place, the price, how many, and whether it is always inside.</summary>
	public static List<(string place, int price, int stack, bool sure)> Gifts(int type)
	{
		gifts ??= Ask("treasures", () =>
		{
			var d = new Dictionary<int, List<(object, int, bool)>>();
			void Add(int t, object b, int n, bool sure) => (d.TryGetValue(t, out var l) ? l : d[t] = new()).Add((b, n, sure));
			var all = (IEnumerable)Mutant("Content.UI.LumberjackUI.LumberjackBiomeRegistry").GetMethod("GetBiomes", Any).Invoke(null, null);
			foreach (object b in all)
			{
				var t = b.GetType();
				if (Get(t, "Wood", b) is ValueTuple<int, int> { Item1: > 0 } wood)
					Add(wood.Item1, b, wood.Item2, true);
				foreach (string part in new[] { "Fruits", "Critters" })
					foreach (object q in (IEnumerable)Get(t, part, b))
						foreach (int i in (List<int>)Get(q.GetType(), "types", q))
							Add(i, b, (int)Get(q.GetType(), "stack", q), false);
			}
			return d;
		}, new());
		return Ask("treasures", () => gifts.TryGetValue(type, out var l) ? l.Select(q => ((string)q.biome.GetType().GetMethod("GetLocalizedText", Any).Invoke(q.biome, new object[] { "Name" }), (int)q.biome.GetType().GetMethod("GetBuyPrice", Any).Invoke(q.biome, null), q.stack, q.sure)).DistinctBy(q => q.Item1).ToList() : new(), new());
	}

	private static Dictionary<int, List<Recipe>> bags;
	private static void Trades()
	{
		if (bags != null)
			return;
		bags = new();
		foreach (var r in Main.recipe)
			if (r is { Disabled: false } && !r.createItem.IsAir && r.requiredItem.Count == 1 && ItemID.Sets.BossBag[r.requiredItem[0].type])
				foreach (int key in new[] { r.createItem.type, -r.requiredItem[0].type })
					(bags.TryGetValue(key, out var l) ? l : bags[key] = new()).Add(r);
	}
	/// <summary>Recipes that turn treasure bags into this very thing.</summary>
	public static List<Recipe> ForBags(int type) { Trades(); return bags.TryGetValue(type, out var l) ? l : new(); }
	/// <summary>Everything this treasure bag can be turned into.</summary>
	public static List<Recipe> OfBag(int bag) { Trades(); return bags.TryGetValue(-bag, out var l) ? l : new(); }

	// ---------- energized bosses ----------
	/// <summary>Boss, its bag, its trophy and what it leaves after ten summons at once, as FargoGlobalNPC gives them out.</summary>
	private static readonly Dictionary<int, (int bag, int trophy, string energizer)> swarm = new()
	{
		[NPCID.KingSlime] = (ItemID.KingSlimeBossBag, ItemID.KingSlimeTrophy, "Slime"), [NPCID.EyeofCthulhu] = (ItemID.EyeOfCthulhuBossBag, ItemID.EyeofCthulhuTrophy, "Eye"),
		[NPCID.EaterofWorldsHead] = (ItemID.EaterOfWorldsBossBag, ItemID.EaterofWorldsTrophy, "Worm"), [NPCID.BrainofCthulhu] = (ItemID.BrainOfCthulhuBossBag, ItemID.BrainofCthulhuTrophy, "Brain"),
		[NPCID.DD2DarkMageT1] = (ItemID.DefenderMedal, ItemID.BossTrophyDarkmage, "DarkMage"), [NPCID.Deerclops] = (ItemID.DeerclopsBossBag, ItemID.DeerclopsTrophy, "Deer"), [NPCID.QueenBee] = (ItemID.QueenBeeBossBag, ItemID.QueenBeeTrophy, "Bee"),
		[NPCID.SkeletronHead] = (ItemID.SkeletronBossBag, ItemID.SkeletronTrophy, "Skele"), [NPCID.WallofFlesh] = (ItemID.WallOfFleshBossBag, ItemID.WallofFleshTrophy, "Wall"), [NPCID.QueenSlimeBoss] = (ItemID.QueenSlimeBossBag, ItemID.QueenSlimeTrophy, "QueenSlime"),
		[NPCID.TheDestroyer] = (ItemID.DestroyerBossBag, ItemID.DestroyerTrophy, "Destroy"), [NPCID.Retinazer] = (ItemID.TwinsBossBag, ItemID.RetinazerTrophy, "Twins"), [NPCID.SkeletronPrime] = (ItemID.SkeletronPrimeBossBag, ItemID.SkeletronPrimeTrophy, "Prime"),
		[NPCID.Plantera] = (ItemID.PlanteraBossBag, ItemID.PlanteraTrophy, "Plant"), [NPCID.Golem] = (ItemID.GolemBossBag, ItemID.GolemTrophy, "Golem"), [NPCID.DD2Betsy] = (ItemID.BossBagBetsy, ItemID.BossTrophyBetsy, "Betsy"),
		[NPCID.DukeFishron] = (ItemID.FishronBossBag, ItemID.DukeFishronTrophy, "Fish"), [NPCID.HallowBoss] = (ItemID.FairyQueenBossBag, ItemID.FairyQueenTrophy, "Empress"), [NPCID.CultistBoss] = (ItemID.CultistBossBag, ItemID.AncientCultistTrophy, "Cultist"),
		[NPCID.MoonLordCore] = (ItemID.MoonLordBossBag, ItemID.MoonLordTrophy, "Moon"),
	};

	internal class Energized
	{
		public int Npc, Bag, Trophy, Prize;
		/// <summary>Life and damage for 1, 5 and 10 summons.</summary>
		public List<(int n, int life, int damage)> Rows = new();
		/// <summary>Five bags for every summon, the ordinary one is already among them. The Dark Mage leaves medals instead.</summary>
		public int Bags(int n) => Bag == ItemID.DefenderMedal ? n * 25 - 5 : Npc == NPCID.CultistBoss || !Main.expertMode ? n * 5 - 1 : n * 5;
	}

	private static int Called(ModItem m) => Get(m.GetType(), "npcType", m) is int n ? n == NPCID.DungeonGuardian ? NPCID.SkeletronHead : n : 0;
	private static bool Overload(int type, out ModItem m) => (m = ItemLoader.GetItem(type)) != null && Mutant("Content.Items.Summons.SwarmSummons.SwarmSummonBase")?.IsInstanceOfType(m) == true;

	/// <summary>Numbers of the boss that an energized summon calls: the boss is set up by the mod itself, exactly as it would come.</summary>
	public static Energized Swarm(int type)
	{
		if (!Overload(type, out var m))
			return null;
		return Ask("energized " + m.Name, () =>
		{
			var res = new Energized { Npc = Called(m) };
			if (res.Npc <= 0)
				return null;
			if (swarm.TryGetValue(res.Npc, out var s))
				(res.Bag, res.Trophy, res.Prize) = (s.bag, s.trophy, GuideData.Item("Fargowiltas/Energizer" + s.energizer));
			var mod = Mutant("Fargowiltas");
			// the mod keeps the strength of the fight in its own fields: they are put back after the question
			var kept = mod.GetFields(Any).Where(f => f.IsStatic && !f.IsInitOnly && !f.IsLiteral && f.Name.Contains("Swarm")).Select(f => (f, v: f.GetValue(null))).ToList();
			try
			{
				foreach (int n in new[] { 1, 5, 10 })
				{
					mod.GetField("SwarmSetDefaults", Any).SetValue(null, true);
					mod.GetField("SwarmItemsUsed", Any).SetValue(null, n);
					var q = new NPC();
					q.SetDefaults(res.Npc);
					res.Rows.Add((n, q.lifeMax, q.damage));
				}
			}
			finally
			{
				foreach (var (f, v) in kept)
					f.SetValue(null, v);
			}
			return res;
		});
	}

	private static Dictionary<int, (int summon, int npc)> prizes;
	/// <summary>Which summon has to be used ten times at once to get this energizer.</summary>
	public static (int summon, int npc) Prize(int type)
	{
		prizes ??= Ask("energizers", () =>
		{
			var d = new Dictionary<int, (int, int)>();
			foreach (int t in ContentSamples.ItemsByType.Keys)
				if (t >= ItemID.Count && Overload(t, out var m) && Called(m) is > 0 and var npc && swarm.TryGetValue(npc, out var s) && GuideData.Item("Fargowiltas/Energizer" + s.energizer) is > 0 and var prize)
					d.TryAdd(prize, (t, npc));
			if (GuideData.Item("Fargowiltas/EnergizerDG") is > 0 and var dg && d.Values.FirstOrDefault(q => q.Item2 == NPCID.SkeletronHead).Item1 is > 0 and var skull)
				d.TryAdd(dg, (skull, NPCID.DungeonGuardian));
			return d;
		}, new());
		return prizes.GetValueOrDefault(type);
	}
}
