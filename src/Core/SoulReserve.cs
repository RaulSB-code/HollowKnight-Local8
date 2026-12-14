using UnityEngine;

namespace KO.HollowKnight8;

internal static class SoulReserve
{
	internal static void Tick(PlayerSlot p)
	{
		bool primary = p.Index == 0;
		var session = Plugin.Self.Session;
		var data = session.Data;
		if (primary && (p != session.Primary || PlayerContext.Current != null || data == null)) return;

		// Native HUD callbacks can change P1 after the frame's initial Capture.
		int soul = primary ? data.MPCharge : p.Vitals.Soul;
		int reserve = primary ? data.MPReserve : p.Vitals.Reserve;
		int maximum = primary ? data.maxMP : p.Vitals.MaxSoul;
		if (!p.Alive || !p.Ready || p.Reviving || p.Hero.cState.focusing || p.Hero.controlReqlinquished
			|| BossSequenceController.BoundSoul || reserve <= 0 || soul >= maximum)
		{
			p.ReserveClock = 0f;
			p.LastReserve = -1;
			return;
		}
		// Give the native transfer priority. Each external drain restarts the
		// grace period. Our own writes update the baseline below.
		if (primary && (p.LastReserve < 0 || reserve < p.LastReserve))
			p.ReserveClock = -0.15f;
		p.LastReserve = reserve;
		p.ReserveClock = Mathf.Min(0.25f, p.ReserveClock + Time.deltaTime);
		int budget = Mathf.FloorToInt(p.ReserveClock * 30f);
		if (budget <= 0) return;
		p.ReserveClock -= budget / 30f;
		int amount = RecoveryRules.ReserveTransfer(soul, maximum, reserve, budget);
		if (amount == 0) return;

		p.LastReserve = p.Vitals.Reserve = reserve - amount;
		p.Vitals.Soul = soul + amount;
		if (primary)
		{
			// A full Commit would also write health, charms and room state.
			data.MPReserve = p.Vitals.Reserve;
			data.MPCharge = p.Vitals.Soul;
		}
		else session.Commit(p);
	}
}
