using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using GamesFinder.Orchestrator.Services.DomainServices;
using NSubstitute;

namespace GamesFinder.Orchestrator.Tests.Services;

public class UserWishlistServiceTests
{
  private static readonly Guid UserId = Guid.NewGuid();
  private static readonly Guid GameId = Guid.NewGuid();

  private readonly IUserDataRepository _userDataRepository = Substitute.For<IUserDataRepository>();
  private readonly IGameRepository _gameRepository = Substitute.For<IGameRepository>();

  public UserWishlistServiceTests()
  {
    _gameRepository.ExistsAsync(GameId).Returns(true);
  }

  private UserWishlistService CreateService() => new(_userDataRepository, _gameRepository);

  [Fact]
  public async Task AddAsync_NoUserData_CreatesTheWishlistAtVersionZero()
  {
    _userDataRepository.TryReplaceWishlistAsync(default, default, default!).ReturnsForAnyArgs(true);

    var result = await CreateService().AddAsync(UserId, GameId);

    Assert.Equal(EWishlistChangeResult.Done, result);
    await _userDataRepository.Received(1).TryReplaceWishlistAsync(UserId, 0,
      Arg.Is<List<UserWishlistItem>>(w => w.Count == 1 && w[0].GameId == GameId && w[0].IsManual));
  }

  [Fact]
  public async Task AddAsync_UnknownGame_DoesNotWrite()
  {
    var result = await CreateService().AddAsync(UserId, Guid.NewGuid());

    Assert.Equal(EWishlistChangeResult.GameNotFound, result);
    await _userDataRepository.DidNotReceiveWithAnyArgs().TryReplaceWishlistAsync(default, default, default!);
  }

  [Fact]
  public async Task RemoveAsync_RefusedChange_DoesNotWrite()
  {
    _userDataRepository.GetByIdAsync(UserId).Returns(new UserData(UserId));

    var result = await CreateService().RemoveAsync(UserId, GameId);

    Assert.Equal(EWishlistChangeResult.NotFound, result);
    await _userDataRepository.DidNotReceiveWithAnyArgs().TryReplaceWishlistAsync(default, default, default!);
  }

  [Fact]
  public async Task AddAsync_ConcurrentChange_RereadsAndRetries()
  {
    _userDataRepository.GetByIdAsync(UserId).Returns(
      new UserData(UserId) { WishlistVersion = 4 },
      new UserData(UserId) { WishlistVersion = 5 });
    _userDataRepository.TryReplaceWishlistAsync(UserId, 4, Arg.Any<List<UserWishlistItem>>()).Returns(false);
    _userDataRepository.TryReplaceWishlistAsync(UserId, 5, Arg.Any<List<UserWishlistItem>>()).Returns(true);

    var result = await CreateService().AddAsync(UserId, GameId);

    Assert.Equal(EWishlistChangeResult.Done, result);
    await _userDataRepository.Received(2).GetByIdAsync(UserId);
  }

  [Fact]
  public async Task AddAsync_WishlistKeepsChanging_GivesConflict()
  {
    _userDataRepository.TryReplaceWishlistAsync(default, default, default!).ReturnsForAnyArgs(false);

    var result = await CreateService().AddAsync(UserId, GameId);

    Assert.Equal(EWishlistChangeResult.Conflict, result);
    await _userDataRepository.ReceivedWithAnyArgs(UserWishlistService.MaxAttempts)
      .TryReplaceWishlistAsync(default, default, default!);
  }
}
