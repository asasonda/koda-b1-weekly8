using Ewallet.Application.DTOs;
using Ewallet.Application.Repositories;
using Ewallet.Application.Services;
using Moq;

namespace Ewallet.UnitTest.Services;

public class UserServiceTest
{
    private readonly Mock<IUserRepository> _repoUser;
    private readonly UserServices _service;

    public UserServiceTest()
    {
        _repoUser = new Mock<IUserRepository>();
        _service = new UserServices(_repoUser.Object);
    }

    [Fact]
    public async Task GetById_WhenUserNotFound_ShouldReturnNull()
    {
        // Arrage
        long id = 999;
        _repoUser.Setup(repository => 
            repository.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync((UserResponse?)null);

        // Act
        var result = await _service.GetByUserIdAsync(id, CancellationToken.None);

        // Assert
        Assert.Null(result);
        _repoUser.Verify(repository => repository.GetByIdAsync(id, It.IsAny<CancellationToken>()),Times.Once());
    }

    
}