using System;
using System.Collections.Generic;
using System.Linq;
using InControl;
using UnityEngine;

namespace KO.HollowKnight8;

internal static class Controls
{
	private static float nextVirtualProbe;

	private static bool nativeProbeFailed;

	private static bool nativeAddedByMod;

	private static int lastVirtualCount = -1;

	internal static int VirtualCount => Devices().Count(IsVJoy);

	internal static bool NativeActive
	{
		get
		{
			if (InputManager.IsSetup)
			{
				return InputManager.HasDeviceManager<NativeInputDeviceManager>();
			}
			return false;
		}
	}

	private static bool VirtualName(string name)
	{
		if (!string.IsNullOrEmpty(name))
		{
			if (name.IndexOf("vjoy", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return name.IndexOf("virtual joystick", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return true;
		}
		return false;
	}

	internal static bool IsVJoy(InputDevice d)
	{
		if (d is NativeInputDevice nativeInputDevice)
		{
			return VirtualName(nativeInputDevice.Info.name);
		}
		if (d is UnityInputDevice unityInputDevice)
		{
			return VirtualName(unityInputDevice.Meta);
		}
		return false;
	}

	private static bool UnknownVJoy(InputDevice d)
	{
		if (IsVJoy(d))
		{
			return d.IsUnknown;
		}
		return false;
	}

	private static int VirtualIndex(InputDevice d)
	{
		int num = 0;
		foreach (InputDevice item in Devices())
		{
			if (item == d)
			{
				break;
			}
			if (IsVJoy(item))
			{
				num++;
			}
		}
		return num + 1;
	}

	internal static string Label(InputDevice d)
	{
		if (!IsVJoy(d))
		{
			var same = Devices().Where(item => item.Name == d.Name).ToArray();
			int index = Array.IndexOf(same, d);
			return same.Length > 1 && index >= 0 ? d.Name + " #" + (index + 1) : d.Name;
		}
		return "vJoy " + VirtualIndex(d) + " (DirectInput)";
	}

	internal static void ProbeVirtual()
	{
		if (Time.unscaledTime < nextVirtualProbe)
		{
			return;
		}
		nextVirtualProbe = Time.unscaledTime + 2f;
		if (!InputManager.IsSetup || Application.platform != RuntimePlatform.WindowsPlayer)
		{
			return;
		}
		if (!NativeActive)
		{
			nativeAddedByMod = false;
		}
		if (!NativeActive && !nativeProbeFailed && VirtualCount == 0)
		{
			bool flag = !InputManager.HasDeviceManager<UnityInputDeviceManager>();
			bool flag2 = false;
			if (!flag && Time.unscaledTime > 5f)
			{
				try
				{
					flag2 = Input.GetJoystickNames().Any(VirtualName);
				}
				catch (Exception ex)
				{
					Diagnostics.Throttled("VJOY joystick probe", ex);
				}
			}
			if (flag || flag2)
			{
				EnableDirectInput(requested: false);
			}
		}
		int virtualCount = VirtualCount;
		if (virtualCount == lastVirtualCount)
		{
			return;
		}
		lastVirtualCount = virtualCount;
		Diagnostics.Write("VJOY detected=" + virtualCount + " native=" + NativeActive + " total=" + Devices().Count());
		foreach (InputDevice item in Devices().Where(IsVJoy))
		{
			NativeInputDevice nativeInputDevice = item as NativeInputDevice;
			UnityInputDevice unityInputDevice = item as UnityInputDevice;
			Diagnostics.Write("VJOY " + Label(item) + " raw=" + ((nativeInputDevice != null) ? nativeInputDevice.Info.name : unityInputDevice.Meta) + " buttons=" + item.NumUnknownButtons + " axes=" + item.NumUnknownAnalogs + " id=" + ((nativeInputDevice != null) ? nativeInputDevice.Info.location : unityInputDevice.JoystickId.ToString()));
		}
	}

	internal static void EnableDirectInput(bool requested)
	{
		if (!InputManager.IsSetup)
		{
			if (requested)
			{
				Plugin.Self.Notice(UiLocalization.Get("notice.input"));
			}
			return;
		}
		if (NativeActive)
		{
			if (requested)
			{
				Plugin.Self.Notice(string.Format(UiLocalization.Get("notice.direct"), VirtualCount));
			}
			return;
		}
		if (VirtualCount > 0)
		{
			if (requested)
			{
				Plugin.Self.Notice(string.Format(UiLocalization.Get("notice.virtual"), VirtualCount));
			}
			return;
		}
		try
		{
			List<string> list = new List<string>();
			if (!NativeInputDeviceManager.CheckPlatformSupport(list))
			{
				nativeProbeFailed = true;
				Diagnostics.Write("VJOY DirectInput no disponible: " + string.Join("; ", list.ToArray()));
				if (requested)
				{
					Plugin.Self.Notice(UiLocalization.Get("notice.direct_error"));
				}
				return;
			}
			InputManager.AddDeviceManager<NativeInputDeviceManager>();
			nativeAddedByMod = true;
			nativeProbeFailed = false;
			Diagnostics.Write("VJOY DirectInput activado: lector nativo InControl, sin reemplazar los controles del juego.");
			if (requested)
			{
				Plugin.Self.Notice(UiLocalization.Get("notice.scanning"));
			}
		}
		catch (Exception ex)
		{
			nativeProbeFailed = true;
			Diagnostics.Throttled("VJOY DirectInput", ex);
			if (requested)
			{
				Plugin.Self.Notice(UiLocalization.Get("notice.direct_error"));
			}
		}
	}

	internal static IEnumerable<InputDevice> Devices()
	{
		IEnumerable<InputDevice> enumerable = InputManager.Devices.Where((InputDevice d) => d != null && d.IsAttached && !d.Passive);
		if (nativeAddedByMod)
		{
			bool nativeVirtual = enumerable.Any((InputDevice d) => d is NativeInputDevice && IsVJoy(d));
			enumerable = enumerable.Where((InputDevice d) => (!(d is NativeInputDevice) || IsVJoy(d)) && (!nativeVirtual || !(d is UnityInputDevice) || !IsVJoy(d)));
		}
		return enumerable;
	}

	internal static bool JoinPressed(InputDevice d)
	{
		if (d != null)
		{
			if (!d.CommandWasPressed)
			{
				if (UnknownVJoy(d) && d.NumUnknownButtons >= 8)
				{
					return d.GetControl(InputControlType.Button7).WasPressed;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	internal static string Signature(HeroActions actions)
	{
		if (actions != null)
		{
			return string.Join(";", actions.Actions.Select((PlayerAction a) => a.Name + ":" + string.Join(",", a.Bindings.Select((BindingSource b) => b.BindingSourceType.ToString() + "=" + b.Name))));
		}
		return "";
	}

	internal static string Key(InputDevice device)
	{
		if (device == null || device == InputDevice.Null)
		{
			return "Keyboard";
		}
		if (IsVJoy(device))
		{
			NativeInputDevice nativeInputDevice = device as NativeInputDevice;
			UnityInputDevice unityInputDevice = device as UnityInputDevice;
			return "vjoy|" + ((nativeInputDevice != null && !string.IsNullOrEmpty(nativeInputDevice.Info.location)) ? ("location:" + nativeInputDevice.Info.location) : ((unityInputDevice != null) ? ("joystick:" + unityInputDevice.JoystickId) : ("ordinal:" + VirtualIndex(device))));
		}
		// InControl's GUID is generated per object, not a persistent hardware ID.
		if (device is NativeInputDevice native && !string.IsNullOrEmpty(native.Info.location))
			return "native|" + native.Info.location + "|" + device.Name;
		if (device is UnityInputDevice unity)
			return "unity|" + unity.JoystickId + "|" + device.Name;
		int num = 0;
		foreach (InputDevice item in Devices())
		{
			if (item == device)
			{
				break;
			}
			if (item.Name == device.Name)
			{
				num++;
			}
		}
		return device.GUID.ToString("N") + "|" + device.Name + "|" + num;
	}

	internal static InputDevice Find(string key)
	{
		return Find(key, Devices());
	}

	internal static InputDevice Find(string key, IEnumerable<InputDevice> devices)
	{
		if (string.IsNullOrEmpty(key) || key == "Keyboard")
		{
			return InputDevice.Null;
		}
		InputDevice[] available = devices.Where(d => d != null && d != InputDevice.Null && d.IsAttached && !d.Passive).ToArray();
		InputDevice exact = available.FirstOrDefault(d => Key(d) == key);
		if (exact != null) return exact;
		// Upgrade pre-v0.11.1 GUID|name|ordinal preferences without requiring a reset.
		int first = key.IndexOf('|'), last = key.LastIndexOf('|');
		if (first != 32 || last <= first || !Guid.TryParseExact(key.Substring(0, first), "N", out Guid guid) ||
			!int.TryParse(key.Substring(last + 1), out int ordinal) || ordinal < 0) return null;
		string name = key.Substring(first + 1, last - first - 1);
		// Native InControl can reattach the same object at a different list index.
		// Its GUID still identifies it within the session; the ordinal is only a
		// compatibility fallback for preferences from an earlier process.
		InputDevice sameObject = available.FirstOrDefault(d => d.GUID == guid && d.Name == name);
		if (sameObject != null) return sameObject;
		return available.Where(d => d.Name == name).ElementAtOrDefault(ordinal);
	}

	internal static bool IsKeyboard(InputDevice device)
	{
		if (device != null)
		{
			return device == InputDevice.Null;
		}
		return true;
	}

	internal static void Bind(PlayerSlot slot, InputDevice device)
	{
		slot.Device = device ?? InputDevice.Null;
		slot.DeviceKey = Key(slot.Device);
		slot.DeviceName = ((slot.Device == InputDevice.Null) ? UiLocalization.Get("input.keyboard") : Label(slot.Device));
		slot.Connected = slot.Device == InputDevice.Null || slot.Device.IsAttached;
		if (slot.Actions != null)
		{
			slot.Actions.Device = slot.Device;
		}
	}

	internal static void InitPrimary(PlayerSlot slot, HeroActions vanilla, InputDevice device)
	{
		slot.KeyboardProfile = 0;
		slot.Actions = CreateFiltered(vanilla, IsKeyboard(device), device);
		slot.OwnsActions = true;
		Bind(slot, device);
	}

	internal static void InitSecondary(PlayerSlot slot, HeroActions vanilla, InputDevice device, HashSet<int> reservedProfiles = null, bool restoreSaved = true)
	{
		slot.Actions = CreateFiltered(vanilla, IsKeyboard(device), device);
		slot.OwnsActions = true;
		Bind(slot, device);
		if (device == InputDevice.Null)
		{
			var used = reservedProfiles ?? new HashSet<int>(Local8Runtime.Self.Session.Players
				.Where(p => p.Index != slot.Index && IsKeyboard(p.Device)).Select(p => p.KeyboardProfile));
			int num = slot.KeyboardProfile;
			if (num < 0 || num > 3 || used.Contains(num)) num = Enumerable.Range(0, 4).Where(i => !used.Contains(i)).DefaultIfEmpty(-1).First();
			if (num < 0) throw new InvalidOperationException("No free keyboard profile");
			slot.KeyboardProfile = num;
			switch (num)
			{
			case 0:
				slot.Actions.left.ClearBindings();
				slot.Actions.right.ClearBindings();
				slot.Actions.up.ClearBindings();
				slot.Actions.down.ClearBindings();
				slot.Actions.jump.ClearBindings();
				slot.Actions.attack.ClearBindings();
				slot.Actions.cast.ClearBindings();
				slot.Actions.focus.ClearBindings();
				slot.Actions.quickCast.ClearBindings();
				slot.Actions.dreamNail.ClearBindings();
				slot.Actions.dash.ClearBindings();
				slot.Actions.superDash.ClearBindings();
				slot.Actions.pause.ClearBindings();
				slot.Actions.openInventory.ClearBindings();
				slot.Actions.quickMap.ClearBindings();
				slot.Actions.menuSubmit.ClearBindings();
				slot.Actions.menuCancel.ClearBindings();
				slot.Actions.textSpeedup.ClearBindings();
				slot.Actions.skipCutscene.ClearBindings();
				slot.Actions.paneLeft.ClearBindings();
				slot.Actions.paneRight.ClearBindings();
				slot.Actions.left.AddBinding(new KeyBindingSource(InControl.Key.A));
				slot.Actions.right.AddBinding(new KeyBindingSource(InControl.Key.D));
				slot.Actions.up.AddBinding(new KeyBindingSource(InControl.Key.W));
				slot.Actions.down.AddBinding(new KeyBindingSource(InControl.Key.S));
				slot.Actions.jump.AddBinding(new KeyBindingSource(InControl.Key.Space));
				slot.Actions.attack.AddBinding(new KeyBindingSource(InControl.Key.Q));
				slot.Actions.cast.AddBinding(new KeyBindingSource(InControl.Key.C));
				slot.Actions.focus.AddBinding(new KeyBindingSource(InControl.Key.X));
				slot.Actions.quickCast.AddBinding(new KeyBindingSource(InControl.Key.Z));
				slot.Actions.dreamNail.AddBinding(new KeyBindingSource(InControl.Key.Key1));
				slot.Actions.dash.AddBinding(new KeyBindingSource(InControl.Key.E));
				slot.Actions.superDash.AddBinding(new KeyBindingSource(InControl.Key.Key2));
				slot.Actions.pause.AddBinding(new KeyBindingSource(InControl.Key.Escape));
				slot.Actions.openInventory.AddBinding(new KeyBindingSource(InControl.Key.Key1));
				slot.Actions.quickMap.AddBinding(new KeyBindingSource(InControl.Key.Key2));
				slot.Actions.menuSubmit.AddBinding(new KeyBindingSource(InControl.Key.Q));
				slot.Actions.menuCancel.AddBinding(new KeyBindingSource(InControl.Key.E));
				slot.Actions.textSpeedup.AddBinding(new KeyBindingSource(InControl.Key.Space));
				slot.Actions.skipCutscene.AddBinding(new KeyBindingSource(InControl.Key.Space));
				slot.Actions.paneLeft.AddBinding(new KeyBindingSource(InControl.Key.A));
				slot.Actions.paneRight.AddBinding(new KeyBindingSource(InControl.Key.Key4));
				break;
			case 1:
				slot.Actions.left.ClearBindings();
				slot.Actions.right.ClearBindings();
				slot.Actions.up.ClearBindings();
				slot.Actions.down.ClearBindings();
				slot.Actions.jump.ClearBindings();
				slot.Actions.attack.ClearBindings();
				slot.Actions.cast.ClearBindings();
				slot.Actions.focus.ClearBindings();
				slot.Actions.quickCast.ClearBindings();
				slot.Actions.dreamNail.ClearBindings();
				slot.Actions.dash.ClearBindings();
				slot.Actions.superDash.ClearBindings();
				slot.Actions.pause.ClearBindings();
				slot.Actions.openInventory.ClearBindings();
				slot.Actions.quickMap.ClearBindings();
				slot.Actions.menuSubmit.ClearBindings();
				slot.Actions.menuCancel.ClearBindings();
				slot.Actions.textSpeedup.ClearBindings();
				slot.Actions.skipCutscene.ClearBindings();
				slot.Actions.paneLeft.ClearBindings();
				slot.Actions.paneRight.ClearBindings();
				slot.Actions.left.AddBinding(new KeyBindingSource(InControl.Key.E));
				slot.Actions.right.AddBinding(new KeyBindingSource(InControl.Key.H));
				slot.Actions.up.AddBinding(new KeyBindingSource(InControl.Key.T));
				slot.Actions.down.AddBinding(new KeyBindingSource(InControl.Key.G));
				slot.Actions.jump.AddBinding(new KeyBindingSource(InControl.Key.V));
				slot.Actions.attack.AddBinding(new KeyBindingSource(InControl.Key.Y));
				slot.Actions.cast.AddBinding(new KeyBindingSource(InControl.Key.N));
				slot.Actions.focus.AddBinding(new KeyBindingSource(InControl.Key.Key7));
				slot.Actions.quickCast.AddBinding(new KeyBindingSource(InControl.Key.Key5));
				slot.Actions.dreamNail.AddBinding(new KeyBindingSource(InControl.Key.R));
				slot.Actions.dash.AddBinding(new KeyBindingSource(InControl.Key.B));
				slot.Actions.superDash.AddBinding(new KeyBindingSource(InControl.Key.Key3));
				slot.Actions.pause.AddBinding(new KeyBindingSource(InControl.Key.F9));
				slot.Actions.openInventory.AddBinding(new KeyBindingSource(InControl.Key.Key6));
				slot.Actions.quickMap.AddBinding(new KeyBindingSource(InControl.Key.Key4));
				slot.Actions.menuSubmit.AddBinding(new KeyBindingSource(InControl.Key.Key8));
				slot.Actions.menuCancel.AddBinding(new KeyBindingSource(InControl.Key.Key9));
				slot.Actions.textSpeedup.AddBinding(new KeyBindingSource(InControl.Key.V));
				slot.Actions.skipCutscene.AddBinding(new KeyBindingSource(InControl.Key.B));
				slot.Actions.paneLeft.AddBinding(new KeyBindingSource(InControl.Key.E));
				slot.Actions.paneRight.AddBinding(new KeyBindingSource(InControl.Key.Key6));
				break;
			case 2:
				slot.Actions.left.ClearBindings();
				slot.Actions.right.ClearBindings();
				slot.Actions.up.ClearBindings();
				slot.Actions.down.ClearBindings();
				slot.Actions.jump.ClearBindings();
				slot.Actions.attack.ClearBindings();
				slot.Actions.cast.ClearBindings();
				slot.Actions.focus.ClearBindings();
				slot.Actions.quickCast.ClearBindings();
				slot.Actions.dreamNail.ClearBindings();
				slot.Actions.dash.ClearBindings();
				slot.Actions.superDash.ClearBindings();
				slot.Actions.pause.ClearBindings();
				slot.Actions.openInventory.ClearBindings();
				slot.Actions.quickMap.ClearBindings();
				slot.Actions.menuSubmit.ClearBindings();
				slot.Actions.menuCancel.ClearBindings();
				slot.Actions.textSpeedup.ClearBindings();
				slot.Actions.skipCutscene.ClearBindings();
				slot.Actions.paneLeft.ClearBindings();
				slot.Actions.paneRight.ClearBindings();
				slot.Actions.left.AddBinding(new KeyBindingSource(InControl.Key.J));
				slot.Actions.right.AddBinding(new KeyBindingSource(InControl.Key.L));
				slot.Actions.up.AddBinding(new KeyBindingSource(InControl.Key.W));
				slot.Actions.down.AddBinding(new KeyBindingSource(InControl.Key.K));
				slot.Actions.jump.AddBinding(new KeyBindingSource(InControl.Key.M));
				slot.Actions.attack.AddBinding(new KeyBindingSource(InControl.Key.O));
				slot.Actions.cast.AddBinding(new KeyBindingSource(InControl.Key.Period));
				slot.Actions.focus.AddBinding(new KeyBindingSource(InControl.Key.U));
				slot.Actions.quickCast.AddBinding(new KeyBindingSource(InControl.Key.Key0));
				slot.Actions.dreamNail.AddBinding(new KeyBindingSource(InControl.Key.P));
				slot.Actions.dash.AddBinding(new KeyBindingSource(InControl.Key.Comma));
				slot.Actions.superDash.AddBinding(new KeyBindingSource(InControl.Key.Slash));
				slot.Actions.pause.AddBinding(new KeyBindingSource(InControl.Key.F10));
				slot.Actions.openInventory.AddBinding(new KeyBindingSource(InControl.Key.RightBracket));
				slot.Actions.quickMap.AddBinding(new KeyBindingSource(InControl.Key.Backslash));
				slot.Actions.menuSubmit.AddBinding(new KeyBindingSource(InControl.Key.Semicolon));
				slot.Actions.menuCancel.AddBinding(new KeyBindingSource(InControl.Key.Quote));
				slot.Actions.textSpeedup.AddBinding(new KeyBindingSource(InControl.Key.M));
				slot.Actions.skipCutscene.AddBinding(new KeyBindingSource(InControl.Key.Comma));
				slot.Actions.paneLeft.AddBinding(new KeyBindingSource(InControl.Key.J));
				slot.Actions.paneRight.AddBinding(new KeyBindingSource(InControl.Key.Key8));
				break;
			default:
				slot.Actions.left.ClearBindings();
				slot.Actions.right.ClearBindings();
				slot.Actions.up.ClearBindings();
				slot.Actions.down.ClearBindings();
				slot.Actions.jump.ClearBindings();
				slot.Actions.attack.ClearBindings();
				slot.Actions.cast.ClearBindings();
				slot.Actions.focus.ClearBindings();
				slot.Actions.quickCast.ClearBindings();
				slot.Actions.dreamNail.ClearBindings();
				slot.Actions.dash.ClearBindings();
				slot.Actions.superDash.ClearBindings();
				slot.Actions.pause.ClearBindings();
				slot.Actions.openInventory.ClearBindings();
				slot.Actions.quickMap.ClearBindings();
				slot.Actions.menuSubmit.ClearBindings();
				slot.Actions.menuCancel.ClearBindings();
				slot.Actions.textSpeedup.ClearBindings();
				slot.Actions.skipCutscene.ClearBindings();
				slot.Actions.paneLeft.ClearBindings();
				slot.Actions.paneRight.ClearBindings();
				slot.Actions.left.AddBinding(new KeyBindingSource(InControl.Key.Pad5));
				slot.Actions.right.AddBinding(new KeyBindingSource(InControl.Key.Pad7));
				slot.Actions.up.AddBinding(new KeyBindingSource(InControl.Key.Pad9));
				slot.Actions.down.AddBinding(new KeyBindingSource(InControl.Key.Pad6));
				slot.Actions.jump.AddBinding(new KeyBindingSource(InControl.Key.Pad1));
				slot.Actions.attack.AddBinding(new KeyBindingSource(InControl.Key.Pad8));
				slot.Actions.cast.AddBinding(new KeyBindingSource(InControl.Key.Pad2));
				slot.Actions.focus.AddBinding(new KeyBindingSource(InControl.Key.PadEnter));
				slot.Actions.quickCast.AddBinding(new KeyBindingSource(InControl.Key.PadMinus));
				slot.Actions.dreamNail.AddBinding(new KeyBindingSource(InControl.Key.Pad4));
				slot.Actions.dash.AddBinding(new KeyBindingSource(InControl.Key.Numlock));
				slot.Actions.superDash.AddBinding(new KeyBindingSource(InControl.Key.Pad3));
				slot.Actions.pause.AddBinding(new KeyBindingSource(InControl.Key.F11));
				slot.Actions.openInventory.AddBinding(new KeyBindingSource(InControl.Key.PadPlus));
				slot.Actions.quickMap.AddBinding(new KeyBindingSource(InControl.Key.PadMultiply));
				slot.Actions.menuSubmit.AddBinding(new KeyBindingSource(InControl.Key.PadPeriod));
				slot.Actions.menuCancel.AddBinding(new KeyBindingSource(InControl.Key.Clear));
				slot.Actions.textSpeedup.AddBinding(new KeyBindingSource(InControl.Key.PadPeriod));
				slot.Actions.skipCutscene.AddBinding(new KeyBindingSource(InControl.Key.Clear));
				slot.Actions.paneLeft.AddBinding(new KeyBindingSource(InControl.Key.Pad5));
				slot.Actions.paneRight.AddBinding(new KeyBindingSource(InControl.Key.PadPeriod));
				break;
			}
		}
		KeypadInput.Defaults(slot);
		if (restoreSaved) KeyboardMemory.Restore(slot);
		KeypadInput.RepairMenus(slot);
	}

	internal static bool ResetKeyboard(PlayerSlot slot, HeroActions vanilla)
	{
		if (slot == null || slot.Index <= 0 || slot.Actions == null || !IsKeyboard(slot.Device)) return false;
		var defaults = new PlayerSlot { Index = slot.Index, KeyboardProfile = slot.KeyboardProfile };
		try
		{
			InitSecondary(defaults, vanilla, InputDevice.Null, null, restoreSaved: false);
			// Load into the same action objects, keeping native/menu references valid.
			if (!KeyboardBindingData.TryLoad(slot.Actions, defaults.Actions.Save())) return false;
			KeyboardMemory.Save(slot);
			return true;
		}
		catch (Exception error) { Diagnostics.Throttled("KEYBOARD reset", error); return false; }
		finally { Dispose(defaults); }
	}

	internal static void RebindPrimary(PlayerSlot slot, HeroActions vanilla, InputDevice device)
	{
		// Secondary keyboard bindings belong to that player, including defaults.
		if (slot.Index > 0 && IsKeyboard(slot.Device) && IsKeyboard(device) && slot.Actions != null) return;
		var prepared = Prepare(slot, vanilla, device, null);
		if (slot.Actions != null && slot.Device == prepared.Device && Signature(slot.Actions) == Signature(prepared.Actions))
		{
			Dispose(prepared);
			Bind(slot, device);
			return;
		}
		// Prepare first. A failed rebuild must not destroy the working controls.
		var previous = Commit(slot, prepared);
		if (previous != null) previous.Destroy();
	}

	internal static void Swap(PlayerSlot primary, PlayerSlot other, HeroActions vanilla, InputDevice device)
	{
		var used = new HashSet<int>(Local8Runtime.Self.Session.Players.Where(p => p != primary && p != other && IsKeyboard(p.Device)).Select(p => p.KeyboardProfile));
		if (IsKeyboard(device)) used.Add(0);
		PlayerSlot first = null, second = null;
		try
		{
			first = Prepare(primary, vanilla, device, used);
			second = Prepare(other, vanilla, primary.Device ?? InputDevice.Null, used);
		}
		catch { if (first != null) Dispose(first); if (second != null) Dispose(second); throw; }
		var oldFirst = Commit(primary, first);
		var oldSecond = Commit(other, second);
		if (oldFirst != null) oldFirst.Destroy();
		if (oldSecond != null) oldSecond.Destroy();
	}

	private static PlayerSlot Prepare(PlayerSlot slot, HeroActions vanilla, InputDevice device, HashSet<int> reserved)
	{
		var prepared = new PlayerSlot { Index = slot.Index, KeyboardProfile = slot.KeyboardProfile };
		try
		{
			if (slot.Index == 0) InitPrimary(prepared, vanilla, device);
			else InitSecondary(prepared, vanilla, device, reserved);
			return prepared;
		}
		catch { Dispose(prepared); throw; }
	}

	private static HeroActions Commit(PlayerSlot slot, PlayerSlot prepared)
	{
		HeroActions previous = slot.OwnsActions ? slot.Actions : null;
		slot.Actions = prepared.Actions; slot.OwnsActions = prepared.OwnsActions;
		slot.Device = prepared.Device; slot.DeviceKey = prepared.DeviceKey;
		slot.DeviceName = prepared.DeviceName; slot.Connected = prepared.Connected;
		slot.KeyboardProfile = prepared.KeyboardProfile;
		prepared.Actions = null; prepared.OwnsActions = false;
		return previous;
	}

	private static HeroActions CreateFiltered(HeroActions source, bool keyboard, InputDevice selected)
	{
		HeroActions heroActions = new HeroActions();
		try
		{
		foreach (PlayerAction action in source.Actions)
		{
			PlayerAction playerActionByName = heroActions.GetPlayerActionByName(action.Name);
			if (playerActionByName == null)
			{
				continue;
			}
			foreach (BindingSource binding in action.Bindings)
			{
				BindingSource bindingSource = null;
				KeyBindingSource keyBindingSource = binding as KeyBindingSource;
				if (keyboard && keyBindingSource != null)
				{
					bindingSource = new KeyBindingSource(keyBindingSource.Control);
				}
				MouseBindingSource mouseBindingSource = binding as MouseBindingSource;
				if (keyboard && mouseBindingSource != null)
				{
					bindingSource = new MouseBindingSource(mouseBindingSource.Control);
				}
				DeviceBindingSource deviceBindingSource = binding as DeviceBindingSource;
				if (!keyboard && deviceBindingSource != null && (action != source.quickCast || (deviceBindingSource.Control != InputControlType.RightBumper && deviceBindingSource.Control != InputControlType.RightTrigger)) && (action != source.dash || deviceBindingSource.Control != InputControlType.RightBumper))
				{
					bindingSource = new DeviceBindingSource(deviceBindingSource.Control);
				}
				UnknownDeviceBindingSource unknownDeviceBindingSource = binding as UnknownDeviceBindingSource;
				if (!keyboard && unknownDeviceBindingSource != null)
				{
					bindingSource = new UnknownDeviceBindingSource(unknownDeviceBindingSource.Control);
				}
				if (bindingSource != null)
				{
					playerActionByName.AddBinding(bindingSource);
				}
			}
		}
		if (!keyboard)
		{
			if (UnknownVJoy(selected))
			{
				MapVirtual(heroActions, selected);
			}
			else
			{
				EnsureControllerFallback(heroActions);
				AddIfMissing(heroActions.dash, InputControlType.RightTrigger);
			}
		}
		if (keyboard)
		{
			if (heroActions.pause.Bindings.Count == 0)
			{
				heroActions.pause.AddBinding(new KeyBindingSource(InControl.Key.Escape));
			}
			if (heroActions.menuCancel.Bindings.Count == 0)
			{
				heroActions.menuCancel.AddBinding(new KeyBindingSource(InControl.Key.Escape));
			}
			if (heroActions.menuSubmit.Bindings.Count == 0)
			{
				heroActions.menuSubmit.AddBinding(new KeyBindingSource(InControl.Key.Return));
			}
		}
		if (heroActions.focus.Bindings.Count == 0)
		{
			foreach (BindingSource binding2 in heroActions.cast.Bindings)
			{
				KeyBindingSource keyBindingSource2 = binding2 as KeyBindingSource;
				MouseBindingSource mouseBindingSource2 = binding2 as MouseBindingSource;
				DeviceBindingSource deviceBindingSource2 = binding2 as DeviceBindingSource;
				if (keyBindingSource2 != null)
				{
					heroActions.focus.AddBinding(new KeyBindingSource(keyBindingSource2.Control));
				}
				else if (mouseBindingSource2 != null)
				{
					heroActions.focus.AddBinding(new MouseBindingSource(mouseBindingSource2.Control));
				}
				else if (deviceBindingSource2 != null)
				{
					heroActions.focus.AddBinding(new DeviceBindingSource(deviceBindingSource2.Control));
				}
			}
			return heroActions;
		}
		return heroActions;
		}
		catch { heroActions.Destroy(); throw; }
	}

	private static void MapVirtual(HeroActions a, InputDevice d)
	{
		Axis(a.left, d, 0, InputRangeType.ZeroToMinusOne);
		Axis(a.right, d, 0, InputRangeType.ZeroToOne);
		Axis(a.up, d, 1, InputRangeType.ZeroToMinusOne);
		Axis(a.down, d, 1, InputRangeType.ZeroToOne);
		Button(a.jump, d, 1);
		Button(a.cast, d, 2);
		Button(a.focus, d, 2);
		Button(a.attack, d, 3);
		Button(a.dreamNail, d, 4);
		Button(a.quickMap, d, 5);
		Button(a.dash, d, 6);
		Button(a.superDash, d, 7);
		Button(a.pause, d, 8);
		Button(a.openInventory, d, 9);
		Button(a.quickCast, d, 10);
		Button(a.menuSubmit, d, 1);
		Button(a.menuCancel, d, 2);
		Button(a.textSpeedup, d, 1);
		Button(a.skipCutscene, d, 2);
		Diagnostics.Write("VJOY mapped " + Label(d) + " axes=" + d.NumUnknownAnalogs + " buttons=" + d.NumUnknownButtons);
	}

	private static void Axis(PlayerAction action, InputDevice d, int index, InputRangeType range)
	{
		action.ClearBindings();
		if (d.NumUnknownAnalogs > index)
		{
			action.AddBinding(new UnknownDeviceBindingSource(new UnknownDeviceControl((InputControlType)(400 + index), range)));
		}
	}

	private static void Button(PlayerAction action, InputDevice d, int number)
	{
		action.ClearBindings();
		if (d.NumUnknownButtons >= number)
		{
			action.AddBinding(new UnknownDeviceBindingSource(new UnknownDeviceControl((InputControlType)(499 + number), InputRangeType.ZeroToOne)));
		}
	}

	// Native button resets can leave keyboard-only directions on an
	// already filtered pad, without changing the original action set.
	internal static bool LostDirections(PlayerSlot slot)
	{
		if (slot.Actions == null || !slot.OwnsActions || IsKeyboard(slot.Device)
			|| !slot.Device.IsAttached || UnknownVJoy(slot.Device)) return false;
		var a = slot.Actions;
		return a.Device != slot.Device || !HasPad(a.left) || !HasPad(a.right)
			|| !HasPad(a.up) || !HasPad(a.down);
	}

	private static bool HasPad(PlayerAction action)
	{
		foreach (var binding in action.Bindings)
			if (binding is DeviceBindingSource || binding is UnknownDeviceBindingSource) return true;
		return false;
	}

	private static void EnsureControllerFallback(HeroActions a)
	{
		AddIfEmpty(a.left, InputControlType.LeftStickLeft, InputControlType.DPadLeft);
		AddIfEmpty(a.right, InputControlType.LeftStickRight, InputControlType.DPadRight);
		AddIfEmpty(a.up, InputControlType.LeftStickUp, InputControlType.DPadUp);
		AddIfEmpty(a.down, InputControlType.LeftStickDown, InputControlType.DPadDown);
		AddIfEmpty(a.jump, InputControlType.Action1);
		AddIfEmpty(a.attack, InputControlType.Action3);
		AddIfEmpty(a.dash, InputControlType.RightTrigger);
		AddIfEmpty(a.cast, InputControlType.Action2);
		AddIfEmpty(a.superDash, InputControlType.LeftTrigger);
		AddIfEmpty(a.dreamNail, InputControlType.Action4);
		AddIfEmpty(a.quickMap, InputControlType.LeftBumper);
		AddIfEmpty(a.openInventory, InputControlType.Select);
		AddIfEmpty(a.pause, InputControlType.Start);
		AddIfEmpty(a.menuSubmit, InputControlType.Action1);
		AddIfEmpty(a.menuCancel, InputControlType.Action2);
		AddIfEmpty(a.textSpeedup, InputControlType.Action1);
		AddIfEmpty(a.skipCutscene, InputControlType.Action2);
	}

	private static void AddIfEmpty(PlayerAction action, params InputControlType[] controls)
	{
		if (action.Bindings.Count == 0)
		{
			foreach (InputControlType control in controls)
			{
				action.AddBinding(new DeviceBindingSource(control));
			}
		}
	}

	private static void AddIfMissing(PlayerAction action, InputControlType control)
	{
		if (!action.Bindings.OfType<DeviceBindingSource>().Any((DeviceBindingSource b) => b.Control == control))
		{
			action.AddBinding(new DeviceBindingSource(control));
		}
	}

	internal static void Pump(PlayerSlot slot, bool block)
	{
		if (slot != null && slot.Actions != null)
		{
			slot.Connected = slot.Device == InputDevice.Null || slot.Device.IsAttached;
			slot.InputBlocked = block || slot.ArenaTransfer || !slot.Connected || !Application.isFocused;
			if (slot.InputBlocked)
			{
				slot.Actions.ClearInputState();
			}
			else PvpSpellOnly.Input(slot);
		}
	}

	internal static void Dispose(PlayerSlot slot)
	{
		if (slot.Actions != null && slot.OwnsActions)
		{
			slot.Actions.Destroy();
		}
		slot.Actions = null;
		slot.OwnsActions = false;
	}
}
