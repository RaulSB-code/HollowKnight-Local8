using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KO.HollowKnight8;

internal static class TransitionVote
{
	private sealed class Vote
	{
		internal PlayerSlot Player;
		internal HeroController Hero;
		internal int Scene;
		internal bool CanCancel, RescueHeld, Cancelled;
		internal TransitionPoint Edge;
		internal bool HasSafe, HasPrevious;
		internal Vector3 Safe, Previous, ReturnTo;

		internal string Key;

		internal float At;

		internal int Order;

		internal Action Commit;

		internal string EntryGate;

		internal GameObject Door;

		internal bool WasBlocked;

		internal bool WasKinematic;

		internal float Gravity;

		internal Vector2 Velocity;

		internal readonly Dictionary<Renderer, bool> Renderers = new Dictionary<Renderer, bool>();
	}

	private static readonly Dictionary<int, Vote> votes = new Dictionary<int, Vote>();

	private static float firstAt;

	private static int nextOrder;

	private static bool committing;

	internal static bool Pending => votes.Count > 0;

	internal static float Progress
	{
		get
		{
			if (votes.Count != 0)
			{
				return Mathf.Clamp01((Time.unscaledTime - firstAt) / 5f);
			}
			return 0f;
		}
	}

	internal static void Tally(out int waiting, out int total)
	{
		waiting = total = 0;
		var session = Plugin.Self?.Session;
		if (session == null) return;
		foreach (var player in session.Players)
		{
			if (!player.Alive || !player.Ready || !player.Connected) continue;
			total++;
			if (Holding(player)) waiting++;
		}
	}

	internal static bool Holding(PlayerSlot p)
	{
		if (p != null)
		{
			return votes.TryGetValue(p.Index, out var v) && v.Player == p && v.Hero == p.Hero;
		}
		return false;
	}

	internal static bool CanLeaveDoor(PlayerSlot p)
	{
		return p != null && votes.TryGetValue(p.Index, out var v) && v.CanCancel
			&& v.Player == p && v.Hero == p.Hero
			&& v.Scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
	}

	internal static bool ApproachingExit(CoopSession s)
	{
		if (Pending)
		{
			return true;
		}
		if (s == null || s.Players.Count < 2 || TransitionPoint.TransitionPoints == null)
		{
			return false;
		}
		foreach (TransitionPoint transitionPoint in TransitionPoint.TransitionPoints)
		{
			if (!transitionPoint || transitionPoint.isADoor || string.IsNullOrEmpty(transitionPoint.targetScene))
			{
				continue;
			}
			Collider2D component = transitionPoint.GetComponent<Collider2D>();
			foreach (PlayerSlot player in s.Players)
			{
				if (!player.Alive || !player.Ready)
				{
					continue;
				}
				Vector3 position = player.Hero.transform.position;
				if ((bool)component)
				{
					Bounds bounds = component.bounds;
					if (position.x > bounds.min.x - 3f && position.x < bounds.max.x + 3f && position.y > bounds.min.y - 3f && position.y < bounds.max.y + 3f)
					{
						return true;
					}
				}
				else if ((position - transitionPoint.transform.position).sqrMagnitude < 36f)
				{
					return true;
				}
			}
		}
		return false;
	}

	internal static bool CanDefer(CoopSession s, PlayerSlot p)
	{
		if (!committing && Plugin.Self != null && Plugin.Self.WaitForParty.Value && s != null && s.Active && !BossSequenceController.IsInSequence && s.Gameplay && !s.TeamWipe && s.Players.Count > 1 && p != null && (bool)p.Hero && p.Ready && p.Alive && p.Connected && !p.ArenaTransfer && !EmergencyWarp.Active(p))
		{
			return !PvpMatch.Running;
		}
		return false;
	}

	internal static bool Gate(CoopSession s, PlayerSlot p, TransitionPoint gate, Collider2D collider, Action original)
	{
		if (gate != null && StagTravelRules.SharedRoute(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, gate.targetScene, gate.entryPoint)) return false;
		if (Holding(p))
		{
			return true;
		}
		if (gate != null && (BossFlow(gate.targetScene) || DreamFlow(gate.targetScene)))
		{
			return false;
		}
		if (gate == null || collider == null || collider.gameObject.layer != 9 || gate.isADoor || string.IsNullOrEmpty(gate.targetScene) || string.IsNullOrEmpty(gate.entryPoint) || !CanDefer(s, p))
		{
			return false;
		}
		Add(p, gate.targetScene, original, canCancel: true, edge: gate);
		return true;
	}

	internal static bool Direct(CoopSession s, PlayerSlot p, GameManager manager, GameManager.SceneLoadInfo info)
	{
		if (info != null && StagTravelRules.SharedRoute(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, info.SceneName, info.EntryGateName)) return false;
		if (Holding(p))
		{
			return true;
		}
		if (info != null && (BossFlow(info.SceneName) || DreamFlow(info.SceneName)))
		{
			return false;
		}
		if (info == null || info.GetType() != typeof(GameManager.SceneLoadInfo) || string.IsNullOrEmpty(info.SceneName) || string.IsNullOrEmpty(info.EntryGateName) || !CanDefer(s, p) || ScriptedParty.Active || CoopEnding.Active || ArenaGather.TransferActive)
		{
			return false;
		}
		var source = InteractionRouter.CompleteRoomEntry(p);
		GameObject door = Doorways.WaitSource(p, info, source);
		Add(p, info.SceneName, delegate
		{
			// A native door may already have faded before its load was deferred.
			// That fade is cancelled during the wait, so the actual load must
			// perform its own normal transition fade again.
			info.PreventCameraFadeOut = false;
			info.WaitForSceneTransitionCameraFade = true;
			manager.BeginSceneTransition(info);
		}, info.EntryGateName, door, door || info.HeroLeaveDirection == GlobalEnums.GatePosition.door);
		return true;
	}

	internal static bool WaitingDoor(GameObject door, string scene, string entry)
	{
		if (!door) return false;
		foreach (Vote vote in votes.Values)
			if (vote.Door == door && vote.Key == scene && vote.EntryGate == entry) return true;
		return false;
	}

	private static bool BossFlow(string scene)
	{
		if (!string.IsNullOrEmpty(scene))
		{
			return scene.StartsWith("GG_", StringComparison.Ordinal);
		}
		return false;
	}

	private static bool DreamFlow(string scene)
	{
		if (string.IsNullOrEmpty(scene))
		{
			return false;
		}
		if (scene.StartsWith("Dream_", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("Dream_", StringComparison.OrdinalIgnoreCase);
	}

	private static void Add(PlayerSlot p, string key, Action commit, string entryGate = null, GameObject door = null, bool canCancel = false, TransitionPoint edge = null)
	{
		CrystalDashTransit.CaptureVote(p, key);
		if (votes.ContainsKey(p.Index))
		{
			return;
		}
		Rigidbody2D component = p.Hero.GetComponent<Rigidbody2D>();
		Vote vote = new Vote
		{
			Player = p,
			Hero = p.Hero,
			Scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle,
			CanCancel = canCancel,
			Edge = edge,
			HasSafe = p.HasSafePoint,
			Safe = p.SafePoint,
			HasPrevious = p.HasPreviousSafePoint,
			Previous = p.PreviousSafePoint,
			RescueHeld = canCancel && ActionKeys.Held(p, true),
			Key = key,
			At = Time.unscaledTime,
			Order = nextOrder++,
			Commit = commit,
			EntryGate = entryGate,
			Door = door,
			WasBlocked = p.InputBlocked,
			WasKinematic = ((bool)component && component.isKinematic),
			Gravity = (component ? component.gravityScale : 0f),
			Velocity = (component ? component.velocity : Vector2.zero)
		};
		if (votes.Count == 0)
		{
			firstAt = vote.At;
		}
		votes[p.Index] = vote;
		p.InputBlocked = true;
		if ((bool)component)
		{
			component.velocity = Vector2.zero;
			component.gravityScale = 0f;
			component.isKinematic = true;
		}
		Renderer[] componentsInChildren = p.Hero.GetComponentsInChildren<Renderer>(includeInactive: true);
		foreach (Renderer renderer in componentsInChildren)
		{
			if ((bool)renderer)
			{
				vote.Renderers[renderer] = renderer.enabled;
			}
		}
		Hide(vote);
		RoomWaitVisibility.Tick(Plugin.Self.Session);
		RescueHint.HideDistant();
		Diagnostics.Write("ROOM WAIT P" + (p.Index + 1) + " vote=" + key + " count=" + votes.Count);
	}

	private static void Hide(Vote v)
	{
		foreach (Renderer key in v.Renderers.Keys)
		{
			if ((bool)key)
			{
				key.enabled = false;
			}
		}
	}

	internal static void HideWaiting()
	{
		foreach (Vote value in votes.Values)
		{
			Hide(value);
		}
	}

	private static void Release(Vote v)
	{
		PlayerSlot player = v.Player;
		if (player == null || !player.Hero || v.Hero != player.Hero)
		{
			return;
		}
		player.InputBlocked = v.WasBlocked;
		Rigidbody2D component = player.Hero.GetComponent<Rigidbody2D>();
		if ((bool)component)
		{
			component.isKinematic = v.WasKinematic;
			component.gravityScale = v.Gravity;
			component.velocity = v.Velocity;
		}
		if (!player.Alive)
		{
			return;
		}
		foreach (KeyValuePair<Renderer, bool> renderer in v.Renderers)
		{
			if ((bool)renderer.Key)
			{
				renderer.Key.enabled = renderer.Value;
			}
		}
	}

	// Keep the entry snapshot separate from the live hazard tracker. It may
	// run while the waiting body is frozen at the edge of the room.
	private static bool ReturnPoint(CoopSession s, Vote v, Vector3 at)
	{
		var p = v.Player;
		if (!ArenaGather.Allows(at) || !s.IsSafe(at, p)) return false;
		var body = DuelGround.Body(p);
		var offset = body.center - p.Hero.transform.position;
		foreach (var gate in TransitionPoint.TransitionPoints)
		{
			if (!gate || !gate.enabled || gate.isADoor) continue;
			var trigger = gate.GetComponent<Collider2D>();
			if (!trigger || !trigger.enabled) continue;
			var bounds = trigger.bounds;
			// Leave room for the actor, not just its pivot. Stay2D can
			// otherwise vote again on the very next physics step.
			if (Mathf.Abs(at.x + offset.x - bounds.center.x) <= bounds.extents.x + body.extents.x + .35f
				&& Mathf.Abs(at.y + offset.y - bounds.center.y) <= bounds.extents.y + body.extents.y + .15f)
				return false;
		}
		v.ReturnTo = at;
		return true;
	}

	private static bool PrepareReturn(CoopSession s, Vote v)
	{
		Physics2D.SyncTransforms();
		if (v.HasSafe && ReturnPoint(s, v, v.Safe)) return true;
		if (v.HasPrevious && ReturnPoint(s, v, v.Previous)) return true;
		var p = v.Player;
		var at = p.Hero.transform.position;
		if (ReturnPoint(s, v, at)) return true;
		// If there was no grounded sample, try a short step back inside
		// this entrance. Do not send the actor across a room or to P1.
		if (v.Edge)
		{
			var trigger = v.Edge.GetComponent<Collider2D>();
			if (!trigger) return false;
			var box = trigger.bounds;
			switch (v.Edge.GetGatePosition())
			{
				case GlobalEnums.GatePosition.left: at.x = box.max.x + 1.8f; break;
				case GlobalEnums.GatePosition.right: at.x = box.min.x - 1.8f; break;
				case GlobalEnums.GatePosition.top: at.y = box.min.y - 2f; break;
				case GlobalEnums.GatePosition.bottom: at.y = box.max.y + 2f; break;
				default: return false;
			}
		}
		return s.FindSafePosition(at, p, out var floor) && Vector2.Distance(at, floor) <= 5f
			&& ReturnPoint(s, v, floor);
	}

	internal static void Prompts(out PlayerSlot first, out PlayerSlot second)
	{
		Vote a = null, b = null;
		int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
		foreach (var vote in votes.Values)
		{
			var p = vote.Player;
			if (!vote.CanCancel || vote.Scene != scene || !p.Alive || !p.Connected || !p.Ready || !p.Hero || p.Hero != vote.Hero) continue;
			if (a == null || vote.Order < a.Order) { b = a; a = vote; }
			else if (b == null || vote.Order < b.Order) b = vote;
		}
		first = a?.Player;
		second = b?.Player;
	}

	internal static void Tick(CoopSession s)
	{
		if (votes.Count == 0)
		{
			RoomWaitVisibility.Reset();
			return;
		}
		if (s == null || !s.Active || s.TeamWipe)
		{
			Reset();
			return;
		}
		bool pausedNow = ((bool)GameManager.instance && GameManager.instance.isPaused) || Plugin.Self.Panel;
		int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
		List<Vote> removed = null;
		foreach (Vote waiting in votes.Values)
		{
			var p = waiting.Player;
			bool valid = waiting.Scene == scene && p.Hero && waiting.Hero == p.Hero && p.Alive
				&& p.Ready && p.Connected && s.Players.Contains(p);
			if (valid)
			{
				if (!waiting.CanCancel) continue;
				// Focus loss clears input. Require release on return instead
				// of treating a button held across Alt-Tab as a new press.
				if (!Application.isFocused) { waiting.RescueHeld = true; continue; }
				bool held = ActionKeys.Held(p);
				waiting.Cancelled = held && !waiting.RescueHeld && !pausedNow && s.Gameplay
					&& !p.ArenaTransfer && !ScriptedParty.Active && !CoopEnding.Active
					&& GameManager.instance && !GameManager.instance.IsLoadingSceneTransition
					&& PrepareReturn(s, waiting);
				waiting.RescueHeld = held;
				if (!waiting.Cancelled) continue;
			}
			if (removed == null) removed = new List<Vote>();
			removed.Add(waiting);
		}
		if (removed != null) foreach (Vote waiting in removed)
		{
			var p = waiting.Player;
			votes.Remove(p.Index);
			Release(waiting);
			if (!waiting.Cancelled) continue;
			EmergencyWarp.Consume(p);
			CrystalDashTransit.Cancel(p);
			using (PlayerContext.Enter(p))
			{
				WorldRouting.LocalRecovery(p);
				if (waiting.Edge || p.Hero.controlReqlinquished) ActorRecovery.Reset(p);
				var point = waiting.ReturnTo;
				point.z = p.Hero.transform.position.z;
				p.Hero.transform.position = point;
				var body = p.Hero.GetComponent<Rigidbody2D>();
				if (body) { body.position = point; body.velocity = Vector2.zero; }
				p.SafePoint = point;
				p.HasSafePoint = true;
				p.SafeAt = Time.unscaledTime;
				CoopSession.RestoreLivingVisuals(p);
			}
			Diagnostics.Write("ROOM CANCEL P" + (p.Index + 1) + " vote=" + waiting.Key + " safe=" + waiting.ReturnTo);
		}
		if (votes.Count == 0)
		{
			firstAt = 0f;
			RoomWaitVisibility.Reset();
			return;
		}
		if (removed != null)
		{
			firstAt = float.MaxValue;
			foreach (Vote value2 in votes.Values)
			{
				firstAt = Mathf.Min(firstAt, value2.At);
			}
		}
		RoomWaitVisibility.Tick(s);
		if (pausedNow)
		{
			firstAt += Time.unscaledDeltaTime;
			foreach (Vote paused in votes.Values) paused.At += Time.unscaledDeltaTime;
			return;
		}
		int num = 0;
		foreach (PlayerSlot player in s.Players)
		{
			if (player.Alive && player.Ready && player.Connected)
			{
				num++;
			}
		}
		if (Time.unscaledTime - firstAt < 5f && votes.Count < num && Plugin.Self.WaitForParty.Value)
		{
			return;
		}
		Dictionary<string, int> dictionary = new Dictionary<string, int>();
		foreach (Vote value3 in votes.Values)
		{
			dictionary.TryGetValue(value3.Key, out var value);
			dictionary[value3.Key] = value + 1;
		}
		Vote vote = null;
		int num2 = -1;
		foreach (Vote value4 in votes.Values)
		{
			int num3 = dictionary[value4.Key];
			if (num3 > num2 || (num3 == num2 && (vote == null || value4.Order < vote.Order)))
			{
				num2 = num3;
				vote = value4;
			}
		}
		List<Vote> list2 = new List<Vote>(votes.Values);
		votes.Clear();
		RoomWaitVisibility.Reset();
		if (vote == null)
		{
			return;
		}
		Diagnostics.Write("ROOM CHOICE " + vote.Key + " votes=" + num2 + " total=" + num);
		foreach (Vote item2 in list2)
		{
			Release(item2);
		}
		Commit(vote);
	}

	private static void Commit(Vote winner)
	{
		committing = true;
		try
		{
			using (PlayerContext.Enter(winner.Player)) winner.Commit();
		}
		catch (Exception ex)
		{
			Diagnostics.Throttled("ROOM WAIT commit", ex);
		}
		finally
		{
			committing = false;
		}
	}

	internal static void Reset()
	{
		foreach (Vote value in votes.Values)
		{
			Release(value);
		}
		votes.Clear();
		firstAt = 0f;
		nextOrder = 0;
		committing = false;
		RoomWaitVisibility.Reset();
	}
}
