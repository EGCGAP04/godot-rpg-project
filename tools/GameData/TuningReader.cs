using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace GodotRPGProject.GameData;

/// <summary>
/// Reads the two files the game's numbers come from, <c>Stats/stat_tuning.tres</c> and
/// <c>Combat/combat_tuning.tres</c>, as the values the formulas, the experience curves and the
/// fights take.
/// </summary>
/// <remarks>
/// Unlike every other resource, a tuning has to write all its values: their defaults are 0,
/// the editor leaves out a value equal to its default, and a 0 that nobody chose would pass
/// for a number of the game.
/// </remarks>
public static class TuningReader
{
	/// <summary>What <c>StatTuning</c> exports.</summary>
	public static IReadOnlyList<string> StatProperties { get; } = new[]
	{
		"ArmorKAttack", "ArmorKSkill", "ArmorReductionCapAttack", "ArmorReductionCapSkill",
		"LuckKAttack", "LuckKSkill", "CriticalChanceCapAttack", "CriticalChanceCapSkill",
		"HitChanceFloor",
		"CriticalDamageBase", "CriticalDamageCapAttack", "CriticalDamageCapSkill",
		"EvasionCap",
		"EscapeBase", "EscapeFloor", "EscapeCap",
		"FantasyExperienceBase", "FantasyExperienceExponent", "FantasyHighestLevel",
		"NightmareExperienceBase", "NightmareExperienceExponent", "NightmareHighestLevel"
	};

	/// <summary>What <c>CombatTuning</c> exports.</summary>
	public static IReadOnlyList<string> CombatProperties { get; } = new[]
	{
		"MinimumDamage", "DamageVariationPercent", "DefendReductionPercent", "FocusAttackPercent", "FocusRounds", "MeditatePercent", "MeditateMinimum", "HealMinimum"
	};

	/// <summary>The values the resources hold as an <c>int</c>, which their files must write as whole numbers.</summary>
	public static IReadOnlyList<string> WholeNumbers { get; } = new[]
	{
		"FantasyHighestLevel", "NightmareHighestLevel",
		"MinimumDamage", "DefendReductionPercent", "FocusAttackPercent", "FocusRounds", "MeditatePercent", "MeditateMinimum", "HealMinimum"
	};

	/// <summary>The formulas' tuning and the experience curves a file stands for, or the reasons it is not a tuning.</summary>
	public static (StatTuningValues Tuning, ExperienceCurves Curves, List<string> Problems) ReadStats(string text)
	{
		(Dictionary<string, double> v, List<string> problems) = ReadEvery(text, StatProperties);

		if (problems.Count > 0)
			return (null, null, problems);

		try
		{
			var tuning = new StatTuningValues(
				armorK: new ByAction(v["ArmorKAttack"], v["ArmorKSkill"]),
				armorReductionCap: new ByAction(v["ArmorReductionCapAttack"], v["ArmorReductionCapSkill"]),
				luckK: new ByAction(v["LuckKAttack"], v["LuckKSkill"]),
				criticalChanceCap: new ByAction(v["CriticalChanceCapAttack"], v["CriticalChanceCapSkill"]),
				hitChanceFloor: v["HitChanceFloor"],
				criticalDamageBase: v["CriticalDamageBase"],
				criticalDamageCap: new ByAction(v["CriticalDamageCapAttack"], v["CriticalDamageCapSkill"]),
				evasionCap: v["EvasionCap"],
				escapeBase: v["EscapeBase"],
				escapeFloor: v["EscapeFloor"],
				escapeCap: v["EscapeCap"]);

			var curves = new ExperienceCurves(
				fantasy: new ExperienceCurve(v["FantasyExperienceBase"], v["FantasyExperienceExponent"], (int)v["FantasyHighestLevel"]),
				nightmare: new ExperienceCurve(v["NightmareExperienceBase"], v["NightmareExperienceExponent"], (int)v["NightmareHighestLevel"]));

			return (tuning, curves, problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, null, problems);
		}
	}

	/// <summary>The combat's tuning a file stands for, or the reasons it is not one.</summary>
	public static (CombatTuningValues Tuning, List<string> Problems) ReadCombat(string text)
	{
		(Dictionary<string, double> v, List<string> problems) = ReadEvery(text, CombatProperties);

		if (problems.Count > 0)
			return (null, problems);

		try
		{
			var tuning = new CombatTuningValues(
				minimumDamage: (int)v["MinimumDamage"],
				damageVariationPercent: v["DamageVariationPercent"],
				defendReductionPercent: (int)v["DefendReductionPercent"],
				focusAttackPercent: (int)v["FocusAttackPercent"],
				focusRounds: (int)v["FocusRounds"],
				meditatePercent: (int)v["MeditatePercent"],
				meditateMinimum: (int)v["MeditateMinimum"],
				healMinimum: (int)v["HealMinimum"]);

			return (tuning, problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}

	/// <summary>The <c>Name = number</c> lines of a file, after its <c>[resource]</c> heading.</summary>
	/// <exception cref="ArgumentException">The file has no <c>[resource]</c> section.</exception>
	public static Dictionary<string, double> WrittenValues(string text)
	{
		int start = text.IndexOf("[resource]", StringComparison.Ordinal);

		if (start < 0)
			throw new ArgumentException("The file has no [resource] section.", nameof(text));

		var values = new Dictionary<string, double>();

		foreach (Match match in Regex.Matches(text[start..], @"^(\w+) = (-?\d+(?:\.\d+)?(?:e[+-]?\d+)?)\r?$", RegexOptions.Multiline))
			values.Add(match.Groups[1].Value, double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));

		return values;
	}

	private static (Dictionary<string, double> Values, List<string> Problems) ReadEvery(string text, IReadOnlyList<string> properties)
	{
		ResourceSection resource = ResourceText.Resource(ResourceText.Sections(text), out string missing);

		if (resource == null)
			return (null, new List<string> { missing });

		Dictionary<string, double> values = WrittenValues(text);
		var problems = new List<string>();

		foreach (string name in properties.Where(name => !values.ContainsKey(name)))
		{
			problems.Add(resource.Values.TryGetValue(name, out string written)
				? $"{name} is '{written}', not a number."
				: $"it does not write {name}. A value equal to the resource's default, 0, is left out by the editor.");
		}

		foreach (string name in resource.Properties.Select(pair => pair.Key).Where(name => !properties.Contains(name)))
			problems.Add($"it writes '{name}', which the resource does not have.");

		foreach ((string name, double value) in values.Where(pair => properties.Contains(pair.Key) && WholeNumbers.Contains(pair.Key)))
		{
			if (value != Math.Floor(value) || Math.Abs(value) > int.MaxValue)
				problems.Add($"{name} is {value.ToString(CultureInfo.InvariantCulture)}, not a whole number.");
		}

		return (values, problems);
	}
}
