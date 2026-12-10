using System.Net;
using Geodatenbezug.Models;
using Microsoft.Extensions.Logging;
using Moq;

namespace Geodatenbezug.Processors;

[TestClass]
public class TopicProcessorTest
{
    private readonly Topic topic = new()
    {
        TopicTitle = BaseTopic.lwb_rebbaukataster.GetDescription(),
        Canton = Canton.AG,
        BaseTopic = BaseTopic.lwb_rebbaukataster,
        UpdatedAt = DateTime.Now,
    };

    private Mock<ILogger<Processor>> loggerMock;
    private Mock<IGeodiensteApi> geodiensteApiMock;
    private Mock<IAzureStorage> azureStorageMock;
    private Mock<RebbaukatasterProcessor> processorMock;

    private RebbaukatasterProcessor Processor => processorMock.Object;

    [TestInitialize]
    public void Initialize()
    {
        loggerMock = new Mock<ILogger<Processor>>(MockBehavior.Strict);
        geodiensteApiMock = new Mock<IGeodiensteApi>(MockBehavior.Strict);
        azureStorageMock = new Mock<IAzureStorage>(MockBehavior.Strict);
        processorMock = new Mock<RebbaukatasterProcessor>(geodiensteApiMock.Object, azureStorageMock.Object, loggerMock.Object, topic)
        {
            CallBase = true,
        };
    }

    [TestCleanup]
    public void Cleanup()
    {
        loggerMock.VerifyAll();
    }

    [TestMethod]
    public async Task ExportTopic()
    {
        var processingResult = new ProcessingResult
        {
            Code = HttpStatusCode.Processing,
            TopicTitle = topic.TopicTitle,
            Canton = topic.Canton,
            UpdatedAt = topic.UpdatedAt.Value,
        };
        geodiensteApiMock
            .Setup(api => api.StartExportAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK));
        geodiensteApiMock
            .Setup(api => api.CheckExportStatusAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"success\", \"info\":\"Data ready to be downloaded. Provide your credentials to download the data.\", \"download_url\":\"test.com/data.zip\", \"exported_at\":\"2022-03-24T09:31:05.508\"}"), });
        loggerMock.Setup(LogLevel.Information, $"Export");

        var result = await Processor.ExportTopicAsync(topic);

        Assert.AreEqual("test.com/data.zip", result);
        geodiensteApiMock.Verify(api => api.StartExportAsync(topic), Times.Once);
        geodiensteApiMock.Verify(api => api.CheckExportStatusAsync(topic), Times.Once);
    }

    [TestMethod]
    public async Task ExportTopicOnlyOneExportIn24h()
    {
        var processingResult = new ProcessingResult
        {
            Code = HttpStatusCode.Processing,
            TopicTitle = topic.TopicTitle,
            Canton = topic.Canton,
            UpdatedAt = topic.UpdatedAt.Value,
        };
        geodiensteApiMock
            .Setup(api => api.StartExportAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"error\":\"Only one data export per topic allowed every 24 h\"}"), });
        geodiensteApiMock
            .Setup(api => api.CheckExportStatusAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"success\", \"info\":\"Data ready to be downloaded. Provide your credentials to download the data.\", \"download_url\":\"test.com/data.zip\", \"exported_at\":\"2022-03-24T09:31:05.508\"}"), });
        loggerMock.Setup(LogLevel.Information, $"Export");

        var result = await Processor.ExportTopicAsync(topic);

        Assert.AreEqual("test.com/data.zip", result);
        geodiensteApiMock.Verify(api => api.StartExportAsync(topic), Times.Once);
        geodiensteApiMock.Verify(api => api.CheckExportStatusAsync(topic), Times.Once);
    }

    [TestMethod]
    public async Task ExportTopicStartExportFails()
    {
        var processingResult = new ProcessingResult
        {
            Code = HttpStatusCode.NotFound,
            Reason = "Not Found",
            Info = "Data export information not found. Invalid token?",
            TopicTitle = topic.TopicTitle,
            Canton = topic.Canton,
            UpdatedAt = topic.UpdatedAt.Value,
        };
        geodiensteApiMock
            .Setup(api => api.StartExportAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"error\":\"Data export information not found. Invalid token?\"}"), });
        loggerMock.Setup(LogLevel.Information, $"Export");
        loggerMock.Setup(LogLevel.Error, $"Fehler beim Starten des Exports: {HttpStatusCode.NotFound} - Data export information not found. Invalid token?");

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () => await Processor.ExportTopicAsync(topic), "Export failed");
        Assert.AreEqual(processingResult.Code, Processor.ProcessingResult.Code);
        Assert.AreEqual(processingResult.Reason, Processor.ProcessingResult.Reason);
        Assert.AreEqual(processingResult.Info, Processor.ProcessingResult.Info);
        geodiensteApiMock.Verify(api => api.StartExportAsync(topic), Times.Once);
    }

    [TestMethod]
    public async Task ExportTopicNoDataToExport()
    {
        geodiensteApiMock
            .Setup(api => api.StartExportAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("{\"error\":\"No data to export.\"}"), });
        loggerMock.Setup(LogLevel.Information, $"Export");
        loggerMock.Setup(LogLevel.Warning, $"Keine Daten zum Exportieren vorhanden");

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () => await Processor.ExportTopicAsync(topic));
        Assert.AreEqual(HttpStatusCode.NoContent, Processor.ProcessingResult.Code);
        Assert.AreEqual("No data to export.", Processor.ProcessingResult.Info);
        geodiensteApiMock.Verify(api => api.CheckExportStatusAsync(It.IsAny<Topic>()), Times.Never);
    }

    [TestMethod]
    public async Task ExportTopicCheckExportStatusFailed()
    {
        var processingResult = new ProcessingResult
        {
            Code = HttpStatusCode.OK,
            Reason = "Failed",
            Info = "An unexpected error occurred. Please try again by starting a new data export.",
            TopicTitle = topic.TopicTitle,
            Canton = topic.Canton,
            UpdatedAt = topic.UpdatedAt.Value,
        };
        geodiensteApiMock
            .Setup(api => api.StartExportAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK));
        geodiensteApiMock
            .Setup(api => api.CheckExportStatusAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"failed\", \"info\":\"An unexpected error occurred. Please try again by starting a new data export.\"}"), });
        loggerMock.Setup(LogLevel.Information, $"Export");
        loggerMock.Setup(LogLevel.Error, $"Fehler bei der Statusabfrage des Datenexports: An unexpected error occurred. Please try again by starting a new data export.");

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () => await Processor.ExportTopicAsync(topic), "Export failed");
        Assert.AreEqual(processingResult.Code, Processor.ProcessingResult.Code);
        Assert.AreEqual(processingResult.Reason, Processor.ProcessingResult.Reason);
        Assert.AreEqual(processingResult.Info, Processor.ProcessingResult.Info);
        geodiensteApiMock.Verify(api => api.StartExportAsync(topic), Times.Once);
        geodiensteApiMock.Verify(api => api.CheckExportStatusAsync(topic), Times.Once);
    }

    [TestMethod]
    public async Task ExportTopicCheckExportStatusError()
    {
        var processingResult = new ProcessingResult
        {
            Code = HttpStatusCode.NotFound,
            Reason = "Not Found",
            Info = "Data export information not found. Invalid token?",
            TopicTitle = topic.TopicTitle,
            Canton = topic.Canton,
            UpdatedAt = topic.UpdatedAt.Value,
        };
        geodiensteApiMock
            .Setup(api => api.StartExportAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK));
        geodiensteApiMock
            .Setup(api => api.CheckExportStatusAsync(It.IsAny<Topic>()))
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"error\":\"Data export information not found. Invalid token?\"}"), });
        loggerMock.Setup(LogLevel.Information, $"Export");
        loggerMock.Setup(LogLevel.Error, $"Fehler bei der Statusabfrage des Datenexports: {HttpStatusCode.NotFound} - Data export information not found. Invalid token?");

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () => await Processor.ExportTopicAsync(topic), "Export failed");
        Assert.AreEqual(processingResult.Code, Processor.ProcessingResult.Code);
        Assert.AreEqual(processingResult.Reason, Processor.ProcessingResult.Reason);
        Assert.AreEqual(processingResult.Info, Processor.ProcessingResult.Info);
        geodiensteApiMock.Verify(api => api.StartExportAsync(topic), Times.Once);
        geodiensteApiMock.Verify(api => api.CheckExportStatusAsync(topic), Times.Once);
    }

    [TestMethod]
    public async Task PrepareDataFails()
    {
        var processingResult = new ProcessingResult
        {
            Code = HttpStatusCode.InternalServerError,
            Reason = "Something happened",
            Info = "Inner exception details",
            TopicTitle = topic.TopicTitle,
            Canton = topic.Canton,
            UpdatedAt = topic.UpdatedAt.Value,
        };

        processorMock.Setup(p => p.PrepareDataAsync())
            .Throws(new InvalidOperationException("Something happened", new InvalidOperationException("Inner exception details")));
        loggerMock.Setup(LogLevel.Information, $"Verarbeite Thema");
        loggerMock.Setup(LogLevel.Error, $"Fehler beim Verarbeiten des Themas: Something happened");

        await Processor.ProcessAsync();
        Assert.AreEqual(processingResult.Code, Processor.ProcessingResult.Code);
        Assert.AreEqual(processingResult.Reason, Processor.ProcessingResult.Reason);
        Assert.AreEqual(processingResult.Info, Processor.ProcessingResult.Info);
    }
}
