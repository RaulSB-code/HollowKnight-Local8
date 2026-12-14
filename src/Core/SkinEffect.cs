using UnityEngine;

namespace KO.HollowKnight8;

// Only visible effects need checking. Never serialize a binding into a guest
// cloned from P1. The session binds the guest to its own textures after join.
internal sealed class SkinEffect : MonoBehaviour
{
	[System.NonSerialized] private tk2dSprite sprite;
	[System.NonSerialized] private Renderer target;
	[System.NonSerialized] private tk2dSpriteCollectionData collection;
	[System.NonSerialized] private Texture texture;
	[System.NonSerialized] private MaterialPropertyBlock original;
	private bool applied;

	internal void Bind(tk2dSprite source, Renderer renderer, tk2dSpriteCollectionData atlas, Texture image)
	{
		sprite = source;
		target = renderer;
		collection = atlas;
		texture = image;
		enabled = true;
	}

	private void OnWillRenderObject()
	{
		if (!target || !sprite) return;
		if (texture && sprite.Collection == collection)
		{
			if (original == null)
			{
				original = new MaterialPropertyBlock();
				target.GetPropertyBlock(original);
			}
			SkinBridge.EnsureTexture(target, texture);
			applied = true;
		}
		else if (applied)
		{
			SkinBridge.RestoreAtlas(target, sprite, original);
		}
	}

	internal void Unbind()
	{
		if (applied && target) target.SetPropertyBlock(original);
		applied = false;
		original = null;
		sprite = null;
		target = null;
		collection = null;
		texture = null;
		enabled = false;
	}
}
