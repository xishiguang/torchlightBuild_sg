using TorchlightBuild.Core;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>天赋点规则：等级 − 1 + 16（写死）。</summary>
public class TalentPointsTests
{
    [Theory]
    [InlineData(1, 16)]
    [InlineData(2, 17)]
    [InlineData(10, 25)]
    [InlineData(50, 65)]
    [InlineData(90, 105)]
    [InlineData(100, 115)]
    public void Formula_IsLevelMinusOnePlusSixteen(int level, int expected)
    {
        Assert.Equal(expected, GameConstants.TalentPointsForLevel(level));
    }

    [Fact]
    public void Level_BelowOne_ClampsToOne()
    {
        Assert.Equal(16, GameConstants.TalentPointsForLevel(0));
        Assert.Equal(16, GameConstants.TalentPointsForLevel(-5));
    }

    [Fact]
    public void BuildState_TalentPoints_FollowsLevel()
    {
        BuildState state = new() { Level = 1 };
        Assert.Equal(16, state.TalentPoints);

        state.Level = 30;
        Assert.Equal(45, state.TalentPoints);

        state.Level = 90;
        Assert.Equal(105, state.TalentPoints);

        state.Level = 0; // 超出 1 ~ 100，重置为默认等级 100
        Assert.Equal(100, state.Level);
        Assert.Equal(115, state.TalentPoints);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(45, 45)]
    [InlineData(100, 100)]
    [InlineData(0, 100)]
    [InlineData(-5, 100)]
    [InlineData(101, 100)]
    [InlineData(150, 100)]
    [InlineData(99999, 100)]
    public void BuildState_Level_OutOfRangeResetsToDefault(int input, int expected)
    {
        BuildState state = new() { Level = input };
        Assert.Equal(expected, state.Level);
        Assert.Equal(GameConstants.TalentPointsForLevel(expected), state.TalentPoints);
    }

    [Fact]
    public void BuildState_LevelChange_NotifiesTalentPoints()
    {
        BuildState state = new() { Level = 10 };
        List<string> changed = new();
        state.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? string.Empty);

        state.Level = 11;
        Assert.Contains(nameof(BuildState.TalentPoints), changed);

        changed.Clear();
        state.Level = 11; // 值未变，不通知
        Assert.DoesNotContain(nameof(BuildState.TalentPoints), changed);
    }
}
