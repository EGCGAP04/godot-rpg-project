using Godot;

/// <summary>
/// How a menu reads a press of one of its actions: a key or a button through Godot, a
/// stick through <see cref="StickPresses"/>, so that one push is one press (#117). And
/// which events a menu keeps from Godot's own navigation, so that only the menu moves its
/// focus (#120).
/// </summary>
/// <remarks>
/// <para>
/// A menu keeps its own <see cref="StickPresses"/> and asks about each action at most
/// once per event, every event, before deciding what to do with any, and before the debug
/// overlay's guard: a stick's release is only seen if the event that brings it reaches
/// the state, and one made behind the overlay is a release too. The check on
/// <c>IsAction</c> keeps a motion of another axis, which gives the action a strength of
/// 0, from passing for its release.
/// </para>
/// <para>
/// Godot's GUI moves the focus by itself, and presses the focused button, on the built-in
/// <c>ui_*</c> actions, whose bindings are not the game's. Measured in #120 on the combat
/// screen: <c>ui_right</c> reads the stick from a strength <see cref="StickPresses"/>
/// does not count yet, so one gradual push moved two steps; it takes an arrow's repeats,
/// which the menu ignores; and Space, which is not <c>confirm</c>, chose a command. So a
/// menu marks as handled every event <see cref="IsGodotNavigation"/> answers for, whether
/// it used it or not, except while the debug overlay is open, which navigates with
/// Godot's GUI itself.
/// </para>
/// </remarks>
public static class MenuInput
{
	/// <summary>The built-in actions Godot's GUI acts on by itself while a control has the focus.</summary>
	private static readonly StringName[] GodotNavigation =
	{
		"ui_left", "ui_right", "ui_up", "ui_down", "ui_accept", "ui_select", "ui_focus_next", "ui_focus_prev"
	};

	/// <summary>Whether <paramref name="event"/> is a new press of <paramref name="action"/>.</summary>
	public static bool Pressed(this StickPresses stick, InputEvent @event, string action) =>
		@event is InputEventJoypadMotion
			? @event.IsAction(action) && stick.Press(action, @event.GetActionStrength(action))
			: @event.IsActionPressed(action);

	/// <summary>
	/// Whether Godot's GUI could act on <paramref name="event"/> by itself: any motion of a
	/// stick, and any event of one of its navigation actions, pressed or released, a
	/// repeat or not.
	/// </summary>
	public static bool IsGodotNavigation(InputEvent @event)
	{
		if (@event is InputEventJoypadMotion)
			return true;

		foreach (StringName action in GodotNavigation)
		{
			if (@event.IsAction(action))
				return true;
		}

		return false;
	}
}
