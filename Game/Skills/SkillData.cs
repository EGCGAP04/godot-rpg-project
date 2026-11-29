using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// One skill, authored as a <c>.tres</c> resource: its id, the key of its name, what it
/// costs, whom it is used on and its effects. A new skill is a new file, not new code, and
/// the file is named after the id.
/// </summary>
/// <remarks>
/// <para>
/// The effects live inside the skill's own file, as <see cref="EffectData"/> sub-resources,
/// in the order they apply.
/// </para>
/// <para>
/// Every default is empty or zero, never a real skill's value, as in every resource. A cost
/// of 0 is a valid one, so a file that leaves it out costs nothing. The rules never read
/// this resource: <see cref="ToValues"/> hands them a <see cref="SkillValues"/>, which is
/// where a skill is checked.
/// </para>
/// </remarks>
[GlobalClass]
public partial class SkillData : Resource
{
	/// <summary>A lowercase word such as <c>demo_spark</c>, unique among the skills. Empty by default, so a skill missing one fails a test.</summary>
	[Export]
	public string Id { get; set; } = "";

	/// <summary>The key of the skill's name in <c>Localization/skill.*.po</c>: always <c>skill.&lt;Id&gt;</c>.</summary>
	[Export]
	public string NameKey { get; set; } = "";

	/// <summary>The mana points the skill takes, paid when its turn comes.</summary>
	[Export]
	public int ManaCost { get; set; }

	[Export]
	public SkillTarget Target { get; set; }

	/// <summary>One at least, applied to every target in this order.</summary>
	[Export]
	public Godot.Collections.Array<EffectData> Effects { get; set; } = new();

	/// <summary>
	/// This skill as the plain values the rules read. Throws when something is missing or
	/// wrong, naming the skill, so a broken file stops whoever asks for it.
	/// </summary>
	public SkillValues ToValues()
	{
		var effects = new List<EffectValues>();

		for (int i = 0; i < Effects.Count; i++)
		{
			if (Effects[i] == null)
				throw new ArgumentException($"The skill '{Id}' has an empty entry among its effects.");

			try
			{
				effects.Add(Effects[i].ToValues());
			}
			catch (ArgumentException exception)
			{
				throw new ArgumentException($"The skill '{Id}', effect {i + 1}: {exception.Message}", exception);
			}
		}

		return new SkillValues(Id, NameKey, ManaCost, Target, effects);
	}
}
