using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// Someone who pays attention: heals whoever is badly hurt, and otherwise hits as hard as
/// they can.
/// </summary>
/// <remarks>
/// <para>
/// Each member, in the party's order, takes the first of these that applies:
/// </para>
/// <list type="number">
/// <item>
/// <b>Heal.</b> If someone standing is below <see cref="HurtPercent"/>% of their most health
/// and nobody is healing them this round yet, heal the most hurt of them, by percentage: with
/// a skill if the member has one they can pay for, and if not with an item that is left.
/// </item>
/// <item>
/// <b>Hit.</b> Of the attack and the skills they can pay for, the one with the most base
/// damage in all, every hit on every target added up, aimed by the same
/// <see cref="TargetRule"/> as <see cref="AttackStrategy"/>.
/// </item>
/// </list>
/// <para>
/// Either way a tie goes to the cheapest, and then to the first in the member's list.
/// </para>
/// <para>
/// <b>It never defends, focuses, meditates, flees, nor throws an item at an enemy,</b> and it
/// does not count a hit's chance to miss, the enemy's armor or the health the enemy has left.
/// So what it wins is a floor for someone who plays well, not a ceiling.
/// </para>
/// <para>
/// The amounts are the fight's own, from <see cref="EffectAmounts"/>.
/// </para>
/// </remarks>
public sealed class SensibleStrategy : IPartyStrategy
{
	/// <summary>Below this share of their most health, someone is worth a member's turn.</summary>
	public const int HurtPercent = 45;

	private readonly EffectAmounts _amounts;

	public SensibleStrategy(CombatTuningValues tuning)
	{
		_amounts = new EffectAmounts(tuning);
	}

	public IReadOnlyList<CombatOrder> OrdersFor(CombatRunner fight)
	{
		ArgumentNullException.ThrowIfNull(fight);

		var orders = new List<CombatOrder>();
		var healed = new HashSet<CombatantId>();
		Dictionary<string, int> left = fight.Items.ToDictionary(carried => carried.Item.Id, carried => carried.Count);

		foreach (CombatantId id in fight.MembersToOrder)
		{
			Combatant member = fight.Party[id.Position];
			Combatant hurt = MostHurt(fight.Party.Where(each => !healed.Contains(each.Id)));
			CombatOrder heal = hurt == null ? null : Heal(fight, member, hurt, left);

			if (heal != null)
				healed.Add(hurt.Id);

			orders.Add(heal ?? Hit(fight, member));
		}

		return orders;
	}

	/// <summary>The most hurt of those who need healing, by percentage, the earlier on a tie. Null if nobody does.</summary>
	private static Combatant MostHurt(IEnumerable<Combatant> members) =>
		members
			.Where(member => !member.IsDown && (long)member.HealthPoints * 100 < (long)member.Stats.HealthPoints * HurtPercent)
			.MinBy(member => (double)member.HealthPoints / member.Stats.HealthPoints);

	/// <summary>A heal for someone, or null if the member has no way to give one. An item is taken out of <paramref name="left"/>.</summary>
	private CombatOrder Heal(CombatRunner fight, Combatant member, Combatant hurt, Dictionary<string, int> left)
	{
		SkillValues skill = member.Skills
			.Where(each => each.Target == SkillTarget.OneAlly && fight.CanUseSkill(member.Id, each.Id))
			.OrderByDescending(each => HealthGiven(each.Effects, member, hurt))
			.ThenBy(each => each.ManaCost)
			.FirstOrDefault();

		if (skill != null)
			return new SkillOrder(member.Id, skill.Id, hurt.Id);

		ItemValues item = fight.Items
			.Select(carried => carried.Item)
			.Where(each => each.Target == SkillTarget.OneAlly && left[each.Id] > 0)
			.MaxBy(each => HealthGiven(each.Effects, member, hurt));

		if (item == null)
			return null;

		left[item.Id]--;
		return new ItemOrder(member.Id, item.Id, hurt.Id);
	}

	/// <summary>The health a heal gives, without what is past the target's most.</summary>
	private long HealthGiven(IReadOnlyList<EffectValues> effects, Combatant user, Combatant target) =>
		Math.Min(
			effects.Sum(effect => (long)_amounts.Heal(effect, target.Stats.HealthPoints, user.Level)),
			target.Stats.HealthPoints - target.HealthPoints);

	private CombatOrder Hit(CombatRunner fight, Combatant member)
	{
		int foes = fight.Enemies.Count(enemy => !enemy.IsDown);
		CombatantId target = TargetRule.FirstStanding(fight);

		SkillValues best = member.Skills
			.Where(each => each.Target != SkillTarget.OneAlly && fight.CanUseSkill(member.Id, each.Id))
			.OrderByDescending(each => DamageDone(each, member, foes))
			.ThenBy(each => each.ManaCost)
			.FirstOrDefault();

		// The attack costs nothing, so a skill has to do more to be worth it.
		if (best == null || DamageDone(best, member, foes) <= member.Stats.AttackDamage)
			return new AttackOrder(member.Id, target);

		return new SkillOrder(member.Id, best.Id, best.Target == SkillTarget.AllFoes ? null : target);
	}

	/// <summary>
	/// The base damage of a skill in all. Rounded to nine decimals, as the pipeline does, so
	/// that a share of the attack split over several hits ties with the same share in one.
	/// </summary>
	private double DamageDone(SkillValues skill, Combatant user, int foes) =>
		Math.Round(skill.Effects.Sum(effect => _amounts.BaseDamage(effect, user.Stats, user.Level)) * (skill.Target == SkillTarget.AllFoes ? foes : 1), 9);
}
