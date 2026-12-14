using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace KO.HollowKnight8;

internal static class SkinBridge
{
	private static Type managerType;

	private static MethodInfo getInstalled;

	private static MethodInfo getCurrent;

	private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

	private static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

	private static bool installed;

	private static float nextProbe;

	private static float nextError;

	private static readonly HashSet<string> missing = new HashSet<string>();

	private static readonly Dictionary<string, Texture2D> defaults = new Dictionary<string, Texture2D>();

	internal static bool Available
	{
		get
		{
			Probe();
			return managerType != null;
		}
	}

	internal static void Install()
	{
		if (!installed)
		{
			installed = true;
			Camera.onPreCull = (Camera.CameraCallback)Delegate.Combine(Camera.onPreCull, new Camera.CameraCallback(BeforeRender));
			Camera.onPreRender = (Camera.CameraCallback)Delegate.Combine(Camera.onPreRender, new Camera.CameraCallback(BeforeRender));
		}
	}

	internal static void Uninstall()
	{
		if (installed)
		{
			installed = false;
			Camera.onPreCull = (Camera.CameraCallback)Delegate.Remove(Camera.onPreCull, new Camera.CameraCallback(BeforeRender));
			Camera.onPreRender = (Camera.CameraCallback)Delegate.Remove(Camera.onPreRender, new Camera.CameraCallback(BeforeRender));
		}
	}

	private static readonly int mainTex = Shader.PropertyToID("_MainTex");
	private static int checks, writes, skipped;

	internal static void ResetMetrics() { checks = writes = skipped = 0; }

	internal static string Report()
	{
		string report = "skin_checks=" + checks + " skin_writes=" + writes + " skin_culled=" + skipped;
		ResetMetrics();
		return report;
	}

	internal static void EnsureTexture(Renderer renderer, Texture texture)
	{
		checks++;
		renderer.GetPropertyBlock(block);
		if (block.GetTexture(mainTex) == texture) return;
		block.SetTexture(mainTex, texture);
		renderer.SetPropertyBlock(block);
		writes++;
	}

	private static void BeforeRender(Camera camera)
	{
		Local8Runtime self = Plugin.Self;
		if (!self || !self.Enabled.Value || self.Session == null || !self.Session.Active)
		{
			return;
		}
		int mask = camera ? camera.cullingMask : ~0;
		foreach (PlayerSlot player in self.Session.Players)
		{
			if (!player.SkinApplied || !player.SkinRenderer || !player.SkinTexture)
			{
				continue;
			}
			if ((mask & (1 << player.SkinRenderer.gameObject.layer)) == 0)
			{
				skipped++;
				continue;
			}
			ApplyCurrentAtlas(player);
			if (player.Down || player.Hazard) player.SkinRenderer.enabled = false;
		}
	}

	internal static Texture2D DefaultTexture(string file)
	{
		Probe();
		if (managerType == null)
		{
			return null;
		}
		FieldInfo field = managerType.GetField("Skinables", BindingFlags.Static | BindingFlags.Public);
		IDictionary dictionary = ((field == null) ? null : (field.GetValue(null) as IDictionary));
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(file);
		if (dictionary == null || !dictionary.Contains(fileNameWithoutExtension))
		{
			return null;
		}
		object obj = dictionary[fileNameWithoutExtension];
		PropertyInfo property = obj.GetType().GetProperty("ckTex");
		object obj2 = ((property == null) ? null : property.GetValue(obj, null));
		if (obj2 == null)
		{
			return null;
		}
		FieldInfo field2 = obj2.GetType().GetField("defaultTex");
		Texture2D texture2D = ((field2 == null) ? null : (field2.GetValue(obj2) as Texture2D));
		if ((bool)texture2D)
		{
			return texture2D;
		}
		FieldInfo field3 = obj2.GetType().GetField("defaultSprite");
		Sprite sprite = ((field3 == null) ? null : (field3.GetValue(obj2) as Sprite));
		if (!sprite)
		{
			return null;
		}
		if (defaults.TryGetValue(file, out var value) && (bool)value)
		{
			return value;
		}
		value = HudAssets.FromSprite(sprite);
		if ((bool)value)
		{
			defaults[file] = value;
		}
		return value;
	}

	internal static Texture2D ImageTexture(PlayerSlot p, string file)
	{
		try
		{
			object obj = Find(p.SkinId);
			if (obj == null)
			{
				return null;
			}
			string text = Id(obj) + "/" + file;
			if (textures.TryGetValue(text, out var value) && (bool)value)
			{
				return value;
			}
			if (missing.Contains(text))
			{
				return DefaultTexture(file);
			}
			MethodInfo method = obj.GetType().GetMethod("Exists");
			if (method != null && !(bool)method.Invoke(obj, new object[1] { file }))
			{
				missing.Add(text);
				return DefaultTexture(file);
			}
			MethodInfo method2 = obj.GetType().GetMethod("GetTexture");
			value = ((method2 == null) ? null : (method2.Invoke(obj, new object[1] { file }) as Texture2D));
			if ((bool)value)
			{
				textures[text] = value;
			}
			return value ?? DefaultTexture(file);
		}
		catch (Exception ex)
		{
			Diagnostics.Throttled("SKIN RESOURCE " + file, ex);
			return null;
		}
	}

	internal static void ClearCache()
	{
		foreach (Texture2D value in textures.Values)
		{
			if ((bool)value)
			{
				UnityEngine.Object.Destroy(value);
			}
		}
		textures.Clear();
		foreach (Texture2D value2 in defaults.Values)
		{
			if ((bool)value2)
			{
				UnityEngine.Object.Destroy(value2);
			}
		}
		defaults.Clear();
		missing.Clear();
	}

	private static void Probe()
	{
		if (!(managerType != null) && !(Time.unscaledTime < nextProbe))
		{
			nextProbe = Time.unscaledTime + 2f;
			managerType = Type.GetType("CustomKnight.SkinManager, CustomKnight", throwOnError: false);
			if (!(managerType == null))
			{
				getInstalled = managerType.GetMethod("GetInstalledSkins", BindingFlags.Static | BindingFlags.Public);
				getCurrent = managerType.GetMethod("GetCurrentSkin", BindingFlags.Static | BindingFlags.Public);
				Diagnostics.Write("CUSTOM KNIGHT detected");
			}
		}
	}

	private static string Id(object skin)
	{
		if (skin == null)
		{
			return "";
		}
		MethodInfo method = skin.GetType().GetMethod("GetId");
		if (!(method == null))
		{
			return (string)method.Invoke(skin, null);
		}
		return "";
	}

	private static string Name(object skin)
	{
		if (skin == null)
		{
			return "";
		}
		MethodInfo method = skin.GetType().GetMethod("GetName");
		if (!(method == null))
		{
			return (string)method.Invoke(skin, null);
		}
		return Id(skin);
	}

	private static object Find(string id)
	{
		Probe();
		if (managerType == null)
		{
			return null;
		}
		if (string.IsNullOrEmpty(id))
		{
			if (!(getCurrent == null))
			{
				return getCurrent.Invoke(null, null);
			}
			return null;
		}
		IEnumerable enumerable = ((getInstalled == null) ? null : (getInstalled.Invoke(null, null) as IEnumerable));
		if (enumerable == null)
		{
			return null;
		}
		foreach (object item in enumerable)
		{
			if (string.Equals(Id(item), id, StringComparison.OrdinalIgnoreCase))
			{
				return item;
			}
		}
		if (!(getCurrent == null))
		{
			return getCurrent.Invoke(null, null);
		}
		return null;
	}

	private static Texture2D Texture(object skin)
	{
		if (skin == null)
		{
			return null;
		}
		string key = Id(skin);
		if (textures.TryGetValue(key, out var value) && (bool)value)
		{
			return value;
		}
		MethodInfo method = skin.GetType().GetMethod("Exists");
		if (method != null && !(bool)method.Invoke(skin, new object[1] { "Knight.png" }))
		{
			return null;
		}
		MethodInfo method2 = skin.GetType().GetMethod("GetTexture");
		value = ((method2 == null) ? null : (method2.Invoke(skin, new object[1] { "Knight.png" }) as Texture2D));
		if ((bool)value)
		{
			textures[key] = value;
		}
		return value;
	}

	private static tk2dSpriteCollectionData CollectionFor(tk2dSpriteAnimator animator, string clipName)
	{
		if (!animator) return null;
		var clip = animator.GetClipByName(clipName);
		if (clip?.frames == null || clip.frames.Length == 0) return null;
		var collection = clip.frames[0]?.spriteCollection;
		return collection;
	}

	// tk2d sets materialInst on each frame. Keep the native material and only
	// override _MainTex on this renderer, including when a clip changes atlas.
	private static void ApplyCurrentAtlas(PlayerSlot p)
	{
		var collection = p.SkinSprite ? p.SkinSprite.Collection : null;
		if (collection && p.SkinAtlases.TryGetValue(collection, out var texture) && texture)
		{
			EnsureTexture(p.SkinRenderer, texture);
			return;
		}

		RestoreAtlas(p.SkinRenderer, p.SkinSprite, p.SkinOriginalProperties);
	}

	internal static void RestoreAtlas(Renderer renderer, tk2dSprite sprite, MaterialPropertyBlock original)
	{
		var definition = sprite && sprite.Collection ? sprite.GetCurrentSpriteDef() : null;
		Material native = definition?.materialInst;
		if (!native) native = definition?.material;
		Texture texture = native ? native.mainTexture : null;
		if (texture) EnsureTexture(renderer, texture);
		else renderer.SetPropertyBlock(original);
	}

	private static bool Compatible(Texture texture, int width, int height)
	{
		// Allow scaled sheets, reject a failed LoadImage (2x2) or a wrong aspect.
		return texture && texture.width > 2 && texture.height > 2
			&& (long)texture.width * height == (long)texture.height * width;
	}

	private static void Register(PlayerSlot p, tk2dSpriteCollectionData collection, string file, int width, int height)
	{
		if (!collection || p.SkinAtlases.ContainsKey(collection)) return;
		var texture = file == "Knight.png" ? p.SkinTexture : ImageTexture(p, file);
		if (Compatible(texture, width, height)) p.SkinAtlases.Add(collection, texture);
	}

	private static void BindAtlases(PlayerSlot p, tk2dSpriteAnimator animator)
	{
		// Sprint and DG Warp share the dream gate collection. Wings use
		// Wraiths, whereas Wings.png belongs to the acquisition cutscene.
		Register(p, CollectionFor(animator, "Idle"), "Knight.png", 4096, 4096);
		Register(p, CollectionFor(animator, "Sprint"), "Sprint.png", 512, 1024);
		Register(p, CollectionFor(animator, "Slug Up"), "Unn.png", 1024, 1024);
		Register(p, CollectionFor(animator, "Double Jump Wings 2"), "Wraiths.png", 2048, 2048);

		foreach (var sprite in p.Hero.GetComponentsInChildren<tk2dSprite>(true))
		{
			if (!sprite || sprite == p.SkinSprite || !sprite.Collection) continue;
			var collection = sprite.Collection;
			if (!p.SkinAtlases.ContainsKey(collection))
			{
				switch (collection.spriteCollectionName)
				{
					case "Spell Effects": Register(p, collection, "VS.png", 2048, 2048); break;
					case "Spell Effects Neutral": Register(p, collection, "VoidSpells.png", 2048, 2048); break;
					default: continue;
				}
			}
			var renderer = sprite.GetComponent<Renderer>();
			if (!renderer || !p.SkinAtlases.TryGetValue(collection, out var texture)) continue;
			var effect = sprite.GetComponent<SkinEffect>() ?? sprite.gameObject.AddComponent<SkinEffect>();
			effect.Bind(sprite, renderer, collection, texture);
			p.SkinEffects.Add(effect);
		}
	}

	internal static void Apply(PlayerSlot p)
	{
		if (p == null || !p.Hero) return;
		try
		{
			// A fixed player selection needs no reflection or directory scan on
			// the periodic tick. An empty selection follows Custom Knight live.
			if (p.SkinApplied && !string.IsNullOrEmpty(p.SkinId) && p.SkinId == p.AppliedSkinId
				&& p.SkinTexture && p.SkinSprite && p.SkinRenderer && p.SkinRenderer.gameObject == p.Hero.gameObject)
			{
				ApplyCurrentAtlas(p);
				return;
			}
			object skin = Find(p.SkinId);
			var texture = Texture(skin);
			if (!Compatible(texture, 4096, 4096))
			{
				if (p.SkinApplied) Release(p);
				return;
			}
			var id = Id(skin);
			var renderer = p.Hero.GetComponent<Renderer>();
			var sprite = p.Hero.GetComponent<tk2dSprite>();
			if (!renderer || !sprite)
			{
				Release(p);
				return;
			}
			if (!p.SkinApplied || p.AppliedSkinId != id || p.SkinRenderer != renderer
				|| p.SkinTexture != texture || p.SkinSprite != sprite)
			{
				Release(p);
				p.SkinRenderer = renderer;
				p.SkinSprite = sprite;
				p.SkinTexture = texture;
				p.SkinOriginalProperties = new MaterialPropertyBlock();
				renderer.GetPropertyBlock(p.SkinOriginalProperties);
				BindAtlases(p, p.Hero.GetComponent<tk2dSpriteAnimator>());
				p.AppliedSkinId = id;
				p.SkinApplied = true;
				Diagnostics.Write("SKIN APPLY P" + (p.Index + 1) + "=" + id + " atlases=" + p.SkinAtlases.Count + " effects=" + p.SkinEffects.Count);
			}
			ApplyCurrentAtlas(p);
		}
		catch (Exception ex)
		{
			Release(p);
			if (Time.unscaledTime >= nextError)
			{
				nextError = Time.unscaledTime + 3f;
				Diagnostics.Write("SKIN ERROR P" + (p.Index + 1) + " " + ex);
			}
		}
	}

	internal static void Release(PlayerSlot p)
	{
		if (p == null) return;
		foreach (var effect in p.SkinEffects) if (effect) effect.Unbind();
		p.SkinEffects.Clear();
		p.SkinAtlases.Clear();
		if (p.SkinRenderer && p.SkinOriginalProperties != null)
			p.SkinRenderer.SetPropertyBlock(p.SkinOriginalProperties);
		p.SkinRenderer = null;
		p.SkinTexture = null;
		p.SkinSprite = null;
		p.SkinOriginalProperties = null;
		p.AppliedSkinId = null;
		p.SkinApplied = false;
	}

	internal static bool HasSkin(PlayerSlot p)
	{
		return p?.SkinApplied ?? false;
	}

	internal static string Display(PlayerSlot p)
	{
		object obj = Find(p?.SkinId);
		if (obj != null)
		{
			return Name(obj);
		}
		return UiLocalization.Get("common.skin_missing");
	}

	internal static void Cycle(PlayerSlot p, int direction)
	{
		Probe();
		if (p == null || managerType == null)
		{
			return;
		}
		IEnumerable enumerable = ((getInstalled == null) ? null : (getInstalled.Invoke(null, null) as IEnumerable));
		if (enumerable == null)
		{
			return;
		}
		List<object> list = new List<object>();
		foreach (object item in enumerable)
		{
			list.Add(item);
		}
		if (list.Count != 0)
		{
			string current = Id(Find(p.SkinId));
			int num = list.FindIndex((object x) => Id(x) == current);
			if (num < 0)
			{
				num = 0;
			}
			num = (num + direction + list.Count) % list.Count;
			Release(p);
			p.SkinId = Id(list[num]);
			Local8Mod.Settings.SkinIds[p.Index] = p.SkinId;
			Diagnostics.Write("SKIN SELECT P" + (p.Index + 1) + "=" + p.SkinId);
		}
	}
}
