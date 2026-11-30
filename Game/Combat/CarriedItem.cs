/// <summary>
/// One item a fight carries, and how many: what the inventory of the fight's world had of
/// it when the fight started, for <see cref="CombatRunner.Start"/>, or what is left of it,
/// from <see cref="CombatRunner.Items"/>.
/// </summary>
/// <param name="Item">The item, as the rules read it.</param>
/// <param name="Count">How many: 1 or more going in, and from 0 on once the fight spends them.</param>
public sealed record CarriedItem(ItemValues Item, int Count);
