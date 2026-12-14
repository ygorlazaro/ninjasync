using NinjaSync.Core.Models;
using Xunit;

namespace NinjaSync.Tests;

public class NavigationItemTests
{
    [Fact]
    public void NavigationItem_HasRequiredProperties()
    {
        var item = new NavigationItem
        {
            Key = "Dashboard",
            Title = "Dashboard",
            Icon = "Home",
            ViewModelType = "DashboardViewModel"
        };

        Assert.Equal("Dashboard", item.Key);
        Assert.Equal("Dashboard", item.Title);
        Assert.Equal("Home", item.Icon);
        Assert.Equal("DashboardViewModel", item.ViewModelType);
    }
}

public class ConfigurableCategoryTests
{
    [Fact]
    public void NewCategory_IsNotSelectedByDefault()
    {
        var category = new ConfigurableCategory
        {
            Key = "Appearance",
            Title = "Appearance",
            Description = "Themes, icons, cursors, fonts and wallpaper.",
            Icon = "Palette"
        };

        Assert.False(category.IsSelected);
    }

    [Fact]
    public void Category_CanBeToggled()
    {
        var category = new ConfigurableCategory
        {
            Key = "Appearance",
            Title = "Appearance",
            Description = "Test",
            Icon = "Palette",
            IsSelected = false
        };

        category.IsSelected = true;
        Assert.True(category.IsSelected);

        category.IsSelected = false;
        Assert.False(category.IsSelected);
    }
}
