using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;

namespace FargoGuide;

/// <summary>
/// The book is opened: a thick closed book with a red ribbon, its cover turns over and the sheets follow it like a fan, every sheet by itself.
/// Then the tongues and the panels slide out from under it. Who does not want to wait chooses in the settings that it simply appears, the sliding always stays.
/// </summary>
internal static partial class Book
{
	/// <summary>Speed of the sliding in sixtieths of a second, and where it begins.</summary>
	private const float Unfolding = 42, Covering = .58f;
	/// <summary>How long the cover and the fan take, in sixtieths of a second.</summary>
	private const float Fanning = 66;
	/// <summary>Sheets in the fan, and how thick the closed book is.</summary>
	private const int Fan = 6;
	private const float Thick = 26;
	/// <summary>From the spine to the edge of the leather, the golden corners stand out a little farther.</summary>
	private const float Rind = 484;
	/// <summary>Covering: only the book itself, 1: everything is in its place.</summary>
	private static float opening = 1;
	/// <summary>The cover is on its way, and whether the pictures for it are painted.</summary>
	private static bool staged, bound;
	/// <summary>Chosen in the settings: no cover and no sheets, the open book simply appears.</summary>
	private static bool plain;
	private const float Plainly = 15;
	private static float clock;
	private static int waited, primed, rustle;
	private static RenderTarget2D front, third;
	/// <summary>Where the open book lies. During the opening the origin is somewhere beside it.</summary>
	private static Vector2 home;

	private static float Smooth(float t) => (t = Math.Clamp(t, 0, 1)) * t * (3 - 2 * t);

	/// <summary>Something that slides out goes a little too far and comes back.</summary>
	private static float Slid(float from, float length)
	{
		float t = Math.Clamp((opening - from) / length, 0, 1) - 1;
		return 1 + 1.9f * t * t * t + .9f * t * t;
	}

	/// <summary>Draws something away from its place, in units of the book.</summary>
	private static void Away(float dx, float dy, Action draw)
	{
		var was = O;
		O += new Vector2(dx, dy) * K;
		draw();
		O = was;
	}

	/// <summary>Lays the closed book on the table.</summary>
	/// <returns>True the first time in this world: then the book opens at the way that lies ahead.</returns>
	private static bool Curtain()
	{
		(staged, bound, clock, waited, primed, rustle) = (true, false, 0, 0, 0, 0);
		plain = !GuideConfig.Instance.ShowOpening;
		if (GuidePlayer.Local.Seen("unfolded"))
			return false;
		GuidePlayer.Local.Mark("unfolded");
		return true;
	}

	private static void Settle()
	{
		(staged, opening) = (false, Covering);
		var (a, b) = (front, third);
		(front, third) = (null, null);
		if (a != null || b != null)
			Main.QueueMainThreadAction(() => { a?.Dispose(); b?.Dispose(); });
	}

	/// <summary>One frame of the opening. False when it is over and the book itself has to be drawn.</summary>
	private static bool Play()
	{
		if (!staged)
			return false;
		Main.LocalPlayer.mouseInterface = true;
		PlayerInput.LockVanillaMouseScroll("FargoGuide/Book");
		if (!bound)
		{
			// the pictures are painted before the next frame; if they cannot be painted the book simply lies there open
			if (++waited < 14)
				return true;
			Settle();
			return false;
		}
		clock += Math.Min(beat, 3);
		// nobody has to watch it: a click opens the book at once
		bool enough = clock > 4 && Main.mouseLeft && Main.mouseLeftRelease;
		if (enough)
			Main.mouseLeftRelease = false;
		if (enough || turn < 1 || clock >= (plain ? Plainly : Fanning) || front == null || third == null || old == null || fresh2 == null)
		{
			Settle();
			return false;
		}
		if (plain)
		{
			if (rustle++ == 0)
				SoundEngine.PlaySound(SoundID.Grass with { Volume = .3f, Pitch = .2f });
			Appear(clock / Plainly);
			return true;
		}
		for (; rustle < Fan && clock >= 11 + rustle * 3.9f; rustle++)
			SoundEngine.PlaySound(SoundID.Grass with { Volume = .20f, Pitch = .25f + rustle * .06f, PitchVariance = .2f, MaxInstances = 8 });
		Scene(clock / 60);
		O = home;
		return true;
	}

	// ---------- pictures ----------
	/// <summary>The front of the closed book with the Soul of Eternity in its medal, and beside it the inner side of the cover.</summary>
	private static void Front()
	{
		var pix = Tex("Pixel");
		Crisp(() =>
		{
			Img(Tex("Cover"), 500, 0, 500, H, Color.White);
			// the inner side has the very edge of the open book, so nothing jumps when the first sheet covers it
			Img(Tex("Inner"), 0, 0, 500, H, Color.White);
			int soul = GuideData.Item("FargowiltasSouls/EternitySoul");
			if (soul <= 0)
				return;
			Main.instance.LoadItem(soul);
			var t = TextureAssets.Item[soul].Value;
			var src = Main.itemAnimations[soul]?.GetFrame(t) ?? t.Bounds;
			float z = MathF.Max(1, MathF.Floor(150f / Math.Max(src.Width, src.Height) * 2) / 2);
			Img(t, 758 - src.Width * z / 2, 276 - src.Height * z / 2, src.Width * z, src.Height * z, Color.White, src);
		});
		string s = FargoGuide.T("CoverName");
		float big = Math.Min(1.5f, 1.5f * 320 / Width(s, 1.5f, true)), cx = 758 - Width(s, big, true) / 2;
		Text(s, cx + 2, 427, big, new Color(60, 12, 46), true);
		Text(s, cx, 424, big, new Color(244, 200, 84), true);
	}

	// ---------- one moment ----------
	/// <summary>The open book as one picture: it comes a little nearer while it gets solid.</summary>
	private static void Appear(float t)
	{
		float p = 1 - MathF.Pow(1 - Math.Clamp(t, 0, 1), 3);
		O = home;
		Alpha = p;
		Img(Tex("Shadow"), -70, -40, W + 140, H + 110, Color.White * .55f);
		Alpha = 1;
		Sb.Draw(fresh2, new Vector2(Main.screenWidth, Main.screenHeight) / 2, null, Color.White * p, 0, fresh2.Size() / 2, (.95f + .05f * p) / Main.UIScale, SpriteEffects.None, 0);
	}

	/// <summary>How far below its place the book still is.</summary>
	private static float Pushed(float t) => MathF.Pow(1 - Math.Clamp(t, 0, 1), 3) * 760;

	private static void Scene(float t)
	{
		float ui = Main.UIScale, p = Smooth((t - .08f) / .62f), lift = Thick * (1 - Smooth(t / .58f)), q = lift / Thick;
		// the book consists of many layers: half seen through they would shine through each other, so it never fades in but is pushed onto the table from below
		const float show = 1;
		float cover = MathHelper.Pi * p;
		Span<float> angle = stackalloc float[Fan];
		int risen = 0, landed = 0;
		for (int i = 0; i < Fan; i++)
		{
			angle[i] = MathHelper.Pi * Smooth((t - .13f - .065f * i) / .62f);
			risen += angle[i] > 0 ? 1 : 0;
			landed += angle[i] >= MathHelper.Pi - .001f ? 1 : 0;
		}
		// the closed book lies in the middle, while it opens its spine gets there
		O = home + new Vector2(-W / 4 * (1 - Smooth(p)) + lift / 2, lift / 2 + Pushed(t / .2f)) * K;
		var pix = Tex("Pixel");
		Vector2 From(float x, float y) => (home + new Vector2(x, y) * K) * ui;

		// a part of a painted picture on its place, lifted off the table
		void Part(RenderTarget2D of, float x0, float y0, float x1, float y1, float up)
		{
			Vector2 a = From(x0, y0), b = From(x1, y1);
			var src = new Rectangle((int)MathF.Round(a.X), (int)MathF.Round(a.Y), (int)MathF.Round(b.X) - (int)MathF.Round(a.X), (int)MathF.Round(b.Y) - (int)MathF.Round(a.Y));
			var go = (O - home) * ui - new Vector2(up, up) * K * ui;
			Crisp(() => Sb.Draw(of, (new Vector2(src.X, src.Y) + go) / ui, src, Color.White * show, 0, Vector2.Zero, 1 / ui, SpriteEffects.None, 0));
		}
		// two pictures of other pages take turns, the last sheet brings the page that will be read
		RenderTarget2D Pages(int sheet) => sheet == Fan - 1 ? fresh2 : sheet % 2 == 0 ? third : old;

		float half = 500 * (1 - Math.Clamp(p * 2 - 1, 0, 1));
		Alpha = show;
		Img(Tex("Shadow"), -70 + half, -40, W + 140 - half, H + 110, Color.White * .55f);
		// the ribbon hangs out between the pages and gets to the spine as they turn
		float rx = MathHelper.Lerp(486, 748, q), ry = MathHelper.Lerp(592, 584, q) - lift * .5f;
		if (q < .35f)
			Crisp(() => Img(Tex("Ribbon"), rx, ry, 28, 92, Color.White));
		Part(fresh2, Spine, -4, W + 4, H + 4, 0);
		if (lift > .5f)
		{
			// the paper seen from the side, sheet by sheet from the lower board to the upper one
			float right = MathHelper.Lerp(Spine + LeafW, 992, q), low = MathHelper.Lerp(LeafY + LeafH, 612, q);
			Crisp(() =>
			{
				const int layers = 13;
				for (int k = 0; k <= layers; k++)
				{
					float up = lift * k / layers, shade = k == layers ? 1 : k % 3 == 0 ? .97f : k % 3 == 1 ? .83f : .91f;
					Img(pix, Spine - up, LeafY - up, right - Spine, low - LeafY, new Color((int)(240 * shade), (int)(230 * shade), (int)(202 * shade)));
					if (k == layers / 2 && q >= .35f)
						Img(Tex("Ribbon"), rx, ry, 28, 92, Color.White);
				}
			});
		}
		// the next page that still lies on the right
		Part(risen == 0 ? old : Pages(risen - 1), Spine, LeafY, Spine + LeafW, LeafY + LeafH, lift);
		// under the bend of the pages nothing of the cover may be seen
		if (p >= 1 && landed == 0)
			Part(front, -2, -2, Spine, H + 2, lift);
		if (landed > 0)
			Part(Pages(landed - 1), -4, -4, Spine, H + 4, 0);
		Alpha = 1;
		Sb.End();
		var d = Main.graphics.GraphicsDevice;
		Easel(d);
		var o = O;
		O -= new Vector2(lift, lift) * K;
		// the back of the spine between the two boards
		float back = show * Math.Clamp((1.3f - cover) / .5f, 0, 1);
		if (back > 0)
			Slant(d, pix, P(500, H - 14) * ui, P(536, H - 14) * ui, P(500 + lift, H - 8 + lift) * ui, P(536 + lift, H - 8 + lift) * ui, new Color(104, 24, 72) * back, new Color(72, 14, 50) * back);
		// on the right the last sheets lie below, on the left the first ones do
		for (int i = Fan - 1; i >= 0; i--)
			if (angle[i] > 0 && angle[i] <= MathHelper.PiOver2)
				Bent(d, i == 0 ? old : Pages(i - 1), Pages(i), angle[i], 1.5f, LeafW, LeafY, LeafY + LeafH, 2500, .16f, show, Tone);
		if (p < 1)
			Bent(d, front, front, cover, 0, 500, 0, H, 2300, .34f, show, Tone);
		for (int i = 0; i < Fan; i++)
			if (angle[i] > MathHelper.PiOver2 && angle[i] < MathHelper.Pi - .001f)
				Bent(d, i == 0 ? old : Pages(i - 1), Pages(i), angle[i], 1.5f, LeafW, LeafY, LeafY + LeafH, 2500, .16f, show, Tone);
		O = o;
		Sb.Begin(SpriteSortMode.Deferred, null, null, null, null, null, Main.UIScaleMatrix);

		static float Tone(float slope) => 1 - .22f * MathF.Abs(MathF.Sin(slope));
	}

	private static readonly float[] xs = new float[Bends + 1], zs = new float[Bends + 1], slope = new float[Bends + 1];
	/// <summary>A sheet or a cover that turns around the spine. Its face is read from the right half of one picture, its back from the left half of another.</summary>
	private static void Bent(GraphicsDevice d, RenderTarget2D face, RenderTarget2D back, float a, float curl, float wide, float y0, float y1, float eye, float dark, float show, Func<float, float> tone)
	{
		float ui = Main.UIScale, up = MathF.Sin(a), step = wide / Bends, middle = H * .55f;
		(xs[0], zs[0]) = (0, 0);
		for (int i = 0; i <= Bends; i++)
		{
			slope[i] = a + up * curl * (i / (float)Bends - .35f);
			if (i == 0)
				continue;
			float mid = (slope[i] + slope[i - 1]) / 2;
			xs[i] = xs[i - 1] + MathF.Cos(mid) * step;
			zs[i] = zs[i - 1] + MathF.Sin(mid) * step;
		}
		Vector2 At(int i, float y)
		{
			float near = 1 + zs[i] / eye;
			return P(Spine + xs[i] * near, middle + (y - middle) * near) * ui;
		}
		// its shadow on what lies below
		float reach = Math.Clamp(xs[Bends], -wide, wide), soft = (30 + 60 * up) * (reach < 0 ? -1 : 1);
		var pix = Tex("Pixel");
		Color Shade(float q) => new Color(24, 10, 16) * (q * show);
		Slant(d, pix, P(Spine, y0 + 4) * ui, P(Spine + reach, y0 + 4) * ui, P(Spine, y1 - 4) * ui, P(Spine + reach, y1 - 4) * ui, Shade(dark * up), Shade(dark * up * .8f));
		Slant(d, pix, P(Spine + reach, y0 + 4) * ui, P(Spine + Math.Clamp(reach + soft, -wide, wide), y0 + 4) * ui, P(Spine + reach, y1 - 4) * ui, P(Spine + Math.Clamp(reach + soft, -wide, wide), y1 - 4) * ui, Shade(dark * up * .8f), Shade(0));

		// a board is thick: its edge stands behind it, between the golden corners
		if (up > .15f && curl == 0)
		{
			float at = Rind / wide * Bends;
			int n = (int)at;
			Vector2 Edge(float y) => Vector2.Lerp(At(n, y), At(n + 1, y), at - n);
			Rim(Edge(y0 + 44), Edge(y1 - 44), 3.4f * up, new Color(84, 18, 60) * show);
		}

		// strips that look at the reader with the same side are drawn together, from the spine outwards
		for (int from = 0; from < Bends;)
		{
			bool turned = xs[from + 1] < xs[from];
			int to = from + 1;
			while (to < Bends && xs[to + 1] < xs[to] == turned)
				to++;
			var t = turned ? back : face;
			for (int i = from; i <= to; i++)
			{
				float u = i * step * (turned ? -1 : 1), light = tone(slope[i]);
				Vector2 t0 = (home + new Vector2(Spine + u, y0) * K) * ui, t1 = (home + new Vector2(Spine + u, y1) * K) * ui;
				var c = new Color(light, light * .99f, light * .97f) * show;
				mesh[2 * (i - from)] = new(new Vector3(At(i, y0), 0), c, new Vector2(t0.X / t.Width, t0.Y / t.Height));
				mesh[2 * (i - from) + 1] = new(new Vector3(At(i, y1), 0), c, new Vector2(t1.X / t.Width, t1.Y / t.Height));
			}
			Stripe(d, t, SamplerState.LinearClamp, 2 * (to - from));
			from = to;
		}
		// a sheet has a thin edge
		if (up > .15f && curl != 0)
			Rim(At(Bends, y0 + 2), At(Bends, y1 - 2), .8f, new Color(128, 100, 74) * (show * up * .8f));

		void Rim(Vector2 e0, Vector2 e1, float w, Color c)
		{
			var k = new Vector2(w * K * ui, 0);
			Slant(d, pix, e0 - k, e0 + k, e1 - k, e1 + k, c, c);
		}
	}

	/// <summary>The device is made ready for bent sheets.</summary>
	private static void Easel(GraphicsDevice d)
	{
		paper ??= new BasicEffect(d) { VertexColorEnabled = true, TextureEnabled = true, World = Matrix.Identity, View = Matrix.Identity };
		var port = d.Viewport;
		paper.Projection = Matrix.CreateOrthographicOffCenter(0, port.Width, port.Height, 0, 0, 1);
		(d.BlendState, d.DepthStencilState, d.RasterizerState) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone);
	}

	private static void Stripe(GraphicsDevice d, Texture2D t, SamplerState how, int count)
	{
		paper.Texture = t;
		foreach (var pass in paper.CurrentTechnique.Passes)
		{
			pass.Apply();
			d.SamplerStates[0] = how;
			d.DrawUserPrimitives(PrimitiveType.TriangleStrip, mesh, 0, count);
		}
	}

	/// <summary>Four corners in any place: upper left and right, lower left and right.</summary>
	private static void Slant(GraphicsDevice d, Texture2D t, Vector2 a, Vector2 b, Vector2 c, Vector2 e, Color left, Color right)
	{
		mesh[0] = new(new Vector3(a, 0), left, Vector2.Zero);
		mesh[1] = new(new Vector3(c, 0), left, Vector2.UnitY);
		mesh[2] = new(new Vector3(b, 0), right, Vector2.UnitX);
		mesh[3] = new(new Vector3(e, 0), right, Vector2.One);
		Stripe(d, t, SamplerState.PointClamp, 2);
	}
}
