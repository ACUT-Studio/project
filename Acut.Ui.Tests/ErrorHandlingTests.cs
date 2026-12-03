using System.IO;
using acut.Services;
using acut.ViewModels;
using Acut.Ui.Tests.TestHelpers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Acut.Ui.Tests;

public sealed class ErrorHandlingTests
{
    [Fact]
    public void Menu_ListFailureIsVisible_AndCanBeRetried()
    {
        using var ctx = new UiTestContext();
        ctx.StartAndRegisterSession().Save();
        ctx.SaveRepository.ThrowOnList = true;
        var vm = ctx.Services.GetRequiredService<MainMenuViewModel>();
        Assert.False(vm.CanContinue);
        Assert.False(vm.ContinueCommand.CanExecute(null));
        Assert.NotEmpty(vm.StatusMessage);
        Assert.DoesNotContain("Технічний", vm.StatusMessage);
        // Повторні запити WPF до властивості не звертаються до сховища.
        ctx.SaveRepository.ThrowOnList = false;
        Assert.False(vm.CanContinue);
        vm.RefreshSavesCommand.Execute(null);
        Assert.True(vm.CanContinue);
        Assert.Empty(vm.StatusMessage);
    }

    [Fact]
    public void Menu_CorruptSaveKeepsCurrentScreen_AndShowsSafeMessage()
    {
        using var ctx = new UiTestContext();
        var session = ctx.StartAndRegisterSession();
        session.Save();
        ctx.Navigation.NavigateTo<MainMenuViewModel>();
        var vm = Assert.IsType<MainMenuViewModel>(ctx.Navigation.CurrentViewModel);
        ctx.SaveRepository.ThrowOnLoad = true;
        vm.ContinueCommand.Execute(null);
        Assert.Same(vm, ctx.Navigation.CurrentViewModel);
        Assert.Same(session, ctx.Saves.Current);
        Assert.Contains("пошкоджене", vm.StatusMessage);
        Assert.DoesNotContain("Технічні", vm.StatusMessage);
    }

    [Fact]
    public void Creation_InvalidAppearanceDisablesConfirmation()
    {
        using var ctx = new UiTestContext();
        var vm = ctx.Services.GetRequiredService<CharacterCreationViewModel>();
        vm.Name = "Герой";
        vm.Outfit = "Unknown";
        Assert.NotNull(vm.AppearanceError);
        Assert.False(vm.ConfirmCommand.CanExecute(null));
        vm.ConfirmCommand.Execute(null);
        Assert.Null(ctx.Saves.Current);
        vm.Outfit = "Knight";
        Assert.Null(vm.AppearanceError);
        Assert.True(vm.ConfirmCommand.CanExecute(null));
    }

    [Fact]
    public void ErrorMessages_HideTechnicalDetails_AndClassifyExpectedErrors()
    {
        Assert.True(ErrorMessages.IsRecoverable(new IOException()));
        Assert.True(ErrorMessages.IsRecoverable(new InvalidDataException()));
        Assert.True(ErrorMessages.IsRecoverable(new UnauthorizedAccessException()));
        Assert.False(ErrorMessages.IsRecoverable(new NullReferenceException()));
        Assert.Contains("не знайдено", ErrorMessages.Describe(new FileNotFoundException("secret")));
        Assert.Contains("доступу", ErrorMessages.Describe(new UnauthorizedAccessException("secret")));
        Assert.DoesNotContain("secret", ErrorMessages.Describe(new InvalidOperationException("secret")));
    }
}
