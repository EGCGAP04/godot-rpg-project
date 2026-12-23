using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// <see cref="TuningReader"/> over files written here: each number reaches its own parameter,
/// and a file that is not a tuning says why. The game's own files are
/// <see cref="StatTuningTests"/>' and <see cref="CombatTuningTests"/>'.
/// </summary>
/// <remarks>
/// The simulator measures fights over what this reader gives it, so two numbers swapped would
/// be a wrong report nobody notices. That is why every value in the samples is different.
/// </remarks>
public class TuningReaderTests
{
	private const string Stats = """
		[gd_resource type="Resource" script_class="StatTuning" format=3 uid="uid://sample"]

		[ext_resource type="Script" uid="uid://a" path="res://Stats/StatTuning.cs" id="1_t"]

		[resource]
		script = ExtResource("1_t")
		ArmorKAttack = 101.0
		ArmorKSkill = 102.0
		ArmorReductionCapAttack = 81.0
		ArmorReductionCapSkill = 82.0
		LuckKAttack = 103.0
		LuckKSkill = 104.0
		CriticalChanceCapAttack = 83.0
		CriticalChanceCapSkill = 84.0
		HitChanceFloor = 21.0
		CriticalDamageBase = 151.0
		CriticalDamageCapAttack = 501.0
		CriticalDamageCapSkill = 301.0
		EvasionCap = 41.0
		EscapeBase = 51.0
		EscapeFloor = 11.0
		EscapeCap = 91.0
		FantasyExperienceBase = 12.0
		FantasyExperienceExponent = 1.25
		FantasyHighestLevel = 30
		NightmareExperienceBase = 13.0
		NightmareExperienceExponent = 1.75
		NightmareHighestLevel = 40
		metadata/_custom_type_script = "uid://a"

		""";

	private const string Combat = """
		[gd_resource type="Resource" script_class="CombatTuning" format=3 uid="uid://sample"]

		[ext_resource type="Script" uid="uid://a" path="res://Combat/CombatTuning.cs" id="1_t"]

		[resource]
		script = ExtResource("1_t")
		MinimumDamage = 2
		DamageVariationPercent = 12.5
		DefendReductionPercent = 45
		FocusAttackPercent = 55
		FocusRounds = 4
		MeditatePercent = 35
		MeditateMinimum = 3
		HealMinimum = 5

		""";

	[Fact]
	public void ReadStats_GivesEachNumberToItsOwnParameter()
	{
		(StatTuningValues tuning, ExperienceCurves curves, List<string> problems) = TuningReader.ReadStats(Stats);

		Assert.Empty(problems);
		Assert.Equal(new ByAction(101, 102), tuning.ArmorK);
		Assert.Equal(new ByAction(81, 82), tuning.ArmorReductionCap);
		Assert.Equal(new ByAction(103, 104), tuning.LuckK);
		Assert.Equal(new ByAction(83, 84), tuning.CriticalChanceCap);
		Assert.Equal(21, tuning.HitChanceFloor);
		Assert.Equal(151, tuning.CriticalDamageBase);
		Assert.Equal(new ByAction(501, 301), tuning.CriticalDamageCap);
		Assert.Equal(41, tuning.EvasionCap);
		Assert.Equal(51, tuning.EscapeBase);
		Assert.Equal(11, tuning.EscapeFloor);
		Assert.Equal(91, tuning.EscapeCap);
		Assert.Equal((12, 1.25, 30), (curves.Fantasy.Base, curves.Fantasy.Exponent, curves.Fantasy.HighestLevel));
		Assert.Equal((13, 1.75, 40), (curves.Nightmare.Base, curves.Nightmare.Exponent, curves.Nightmare.HighestLevel));
	}

	[Fact]
	public void ReadCombat_GivesEachNumberToItsOwnParameter()
	{
		(CombatTuningValues tuning, List<string> problems) = TuningReader.ReadCombat(Combat);

		Assert.Empty(problems);
		Assert.Equal(2, tuning.MinimumDamage);
		Assert.Equal(12.5, tuning.DamageVariationPercent);
		Assert.Equal(45, tuning.DefendReductionPercent);
		Assert.Equal(55, tuning.FocusAttackPercent);
		Assert.Equal(4, tuning.FocusRounds);
		Assert.Equal(35, tuning.MeditatePercent);
		Assert.Equal(3, tuning.MeditateMinimum);
		Assert.Equal(5, tuning.HealMinimum);
	}

	[Theory]
	[InlineData("EvasionCap = 41.0\n", "", "it does not write EvasionCap.")]
	[InlineData("EvasionCap = 41.0", "EvasionCap = high", "EvasionCap is 'high', not a number.")]
	[InlineData("EvasionCap = 41.0", "EvasionCap = 41.0\nEvasionCup = 41.0", "it writes 'EvasionCup', which the resource does not have.")]
	[InlineData("FantasyHighestLevel = 30", "FantasyHighestLevel = 30.5", "FantasyHighestLevel is 30.5, not a whole number.")]
	[InlineData("FantasyHighestLevel = 30", "FantasyHighestLevel = 4294967326", "FantasyHighestLevel is 4294967326, not a whole number.")]
	[InlineData("HitChanceFloor = 21.0", "HitChanceFloor = -21.0", "hitChanceFloor")]
	[InlineData("NightmareExperienceBase = 13.0", "NightmareExperienceBase = -13.0", "experience base")]
	[InlineData("[resource]", "[recourse]", "no [resource] section.")]
	public void ReadStats_SaysWhyAFileIsNotATuning(string from, string to, string expected)
	{
		string sample = Stats.Replace("\r\n", "\n");
		Assert.Contains(from, sample);

		(StatTuningValues tuning, ExperienceCurves curves, List<string> problems) = TuningReader.ReadStats(sample.Replace(from, to));

		Assert.Null(tuning);
		Assert.Null(curves);
		Assert.Contains(expected, Assert.Single(problems), StringComparison.OrdinalIgnoreCase);
	}

	[Theory]
	[InlineData("DamageVariationPercent = 12.5\n", "", "it does not write DamageVariationPercent.")]
	[InlineData("FocusRounds = 4", "FocusRounds = 4.5", "FocusRounds is 4.5, not a whole number.")]
	[InlineData("FocusRounds = 4", "FocusRounds = 0", "A focus lasts for some rounds")]
	[InlineData("[resource]", "[recourse]", "no [resource] section.")]
	public void ReadCombat_SaysWhyAFileIsNotATuning(string from, string to, string expected)
	{
		string sample = Combat.Replace("\r\n", "\n");
		Assert.Contains(from, sample);

		(CombatTuningValues tuning, List<string> problems) = TuningReader.ReadCombat(sample.Replace(from, to));

		Assert.Null(tuning);
		Assert.Contains(expected, Assert.Single(problems));
	}

	[Fact]
	public void TheWholeNumbers_AreWhatTheResourcesHoldAsAnInt()
	{
		string[] exported = new[] { ProjectFiles.ReadText("Stats", "StatTuning.cs"), ProjectFiles.ReadText("Combat", "CombatTuning.cs") }
			.SelectMany(source => Regex.Matches(source, @"\[Export\]\s+public\s+int\s+(\w+)\s*\{"))
			.Select(match => match.Groups[1].Value)
			.ToArray();

		Assert.Equal(exported, TuningReader.WholeNumbers);
	}
}
