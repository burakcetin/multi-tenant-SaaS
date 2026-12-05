using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Application.Receipts;
using Expenses.Domain.Entities;
using Moq;

namespace Expenses.UnitTests;

public class ReceiptServiceTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00];

    private readonly Mock<IReceiptRepository> _receipts = new();
    private readonly Mock<IReceiptReader> _reader = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<ICurrentUser> _currentUser = new();

    private ReceiptService CreateService()
    {
        _currentUser.SetupGet(u => u.UserId).Returns(Guid.NewGuid());
        return new ReceiptService(_receipts.Object, _reader.Object, _unitOfWork.Object, _currentUser.Object);
    }

    [Fact]
    public async Task Upload_NonImage_IsRejected_EvenIfNamedJpg()
    {
        var service = CreateService();

        await Assert.ThrowsAsync<BusinessRuleException>(() => service.UploadAsync("fis.jpg", "<html>"u8.ToArray()));
        _receipts.Verify(r => r.Add(It.IsAny<Receipt>()), Times.Never);
    }

    [Fact]
    public async Task Upload_WhenOcrUnavailable_SavesReceiptWithoutFields()
    {
        var service = CreateService();
        _reader.Setup(r => r.ReadTextAsync(Jpeg, "image/jpeg", It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);

        var result = await service.UploadAsync("fis.jpg", Jpeg);

        Assert.False(result.OcrSucceeded);
        Assert.Null(result.TotalAmount);
        _receipts.Verify(r => r.Add(It.IsAny<Receipt>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Upload_ReadsFields_AndReportsDuplicate()
    {
        var service = CreateService();
        var earlierExpense = Guid.NewGuid();
        _reader.Setup(r => r.ReadTextAsync(Jpeg, "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync("Seri : ABD\nSıra : 880780\nTOPLAM 285,00");
        _receipts.Setup(r => r.FindExpenseByDuplicateKeyAsync("SN:ABD-880780", Guid.Empty, It.IsAny<CancellationToken>()))
            .ReturnsAsync(earlierExpense);

        var result = await service.UploadAsync("C:\\fakepath\\fis.jpg", Jpeg);

        Assert.Equal(285m, result.TotalAmount);
        Assert.Equal(earlierExpense, result.DuplicateExpenseId);
        Assert.Equal("fis.jpg", result.FileName);
    }
}
