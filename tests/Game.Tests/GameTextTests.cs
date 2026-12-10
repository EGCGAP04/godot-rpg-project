using System.Collections.Generic;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>Exercises <see cref="GameText"/>: the game's text, read without the engine.</summary>
public class GameTextTests
{
	private const string Header = "msgid \"\"\nmsgstr \"\"\n\"Language: en\\n\"\n";

	private static GameText From(params (string File, string Entries)[] tables)
	{
		var files = new Dictionary<string, string>();

		foreach ((string file, string entries) in tables)
			files.Add(file, $"{Header}\n{entries}");

		return GameText.From(files);
	}

	[Fact]
	public void EveryTable_IsRead()
	{
		GameText text = From(
			("Localization/ui.en.po", "msgid \"ui.yes\"\nmsgstr \"Yes\"\n"),
			("Localization/item.en.po", "msgid \"item.potion\"\nmsgstr \"Potion\"\n"));

		Assert.Equal("Yes", text.Of("ui.yes"));
		Assert.Equal("Potion", text.Of("item.potion"));
	}

	[Fact]
	public void AKeyWithNoText_IsShownAsItIs_AsTheGameDoes()
	{
		GameText text = From(("Localization/ui.en.po", "msgid \"ui.empty\"\nmsgstr \"\"\n\n#, fuzzy\nmsgid \"ui.guessed\"\nmsgstr \"Guessed\"\n"));

		Assert.Equal("ui.empty", text.Of("ui.empty"));
		Assert.Equal("ui.guessed", text.Of("ui.guessed"));
		Assert.Equal("ui.missing", text.Of("ui.missing"));
	}

	[Fact]
	public void AMalformedTable_IsRefused()
	{
		Assert.Throws<DataFileException>(() => GameText.From(new Dictionary<string, string> { ["Localization/ui.en.po"] = "nonsense" }));
	}

	[Fact]
	public void Load_ReadsTheGamesOwn_InTheLanguageAskedFor()
	{
		Assert.Equal("{name} defends.", GameText.Load("en").Of(CombatLog.Defends));
		Assert.NotEqual(GameText.Load("en").Of(CombatLog.Defends), GameText.Load("es").Of(CombatLog.Defends));
	}
}
