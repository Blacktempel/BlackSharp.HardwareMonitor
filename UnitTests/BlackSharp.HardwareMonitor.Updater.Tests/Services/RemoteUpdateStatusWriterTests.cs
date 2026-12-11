// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Updater.Services;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitor.Updater.Tests.Services
{
    /// <summary>
    /// Verifies the updater's status exchange with the service.
    /// </summary>
    [TestClass]
    public sealed class RemoteUpdateStatusWriterTests
    {
        #region Public

        /// <summary>
        /// Verifies that the final status supersedes the cancellable progress for the same update job.
        /// </summary>
        [TestMethod]
        public void CompletionReplacesProgressForTheSameJob()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();
            var path = Path.Combine(root.FullName, "updates", "status.json");

            try
            {
                var arguments = new UpdaterArguments
                {
                    RemoteUpdateJobID      = "job-1",
                    RemoteUpdateStatusPath = path,
                    Repair                 = true,
                };

                var diagnostics  = new UpdaterDiagnostics(arguments.Mode, arguments.CallingApplicationPath);
                var statusWriter = new RemoteUpdateStatusWriter(arguments, diagnostics);

                var jsonOptions = new JsonSerializerOptions
                {
                    Converters = { new JsonStringEnumConverter() },
                };

                // Act
                statusWriter.Write(RemoteUpdateJobState.Downloading, "Downloading", 25D, "1.0.0", "1.0.1", true);
                var progress = JsonSerializer.Deserialize<RemoteUpdateStatus>(File.ReadAllText(path), jsonOptions);

                statusWriter.Write(RemoteUpdateJobState.Completed, null, 100D, "1.0.1", "1.0.1");
                var completion = JsonSerializer.Deserialize<RemoteUpdateStatus>(File.ReadAllText(path), jsonOptions);

                // Assert
                Assert.IsNotNull(progress);
                Assert.AreEqual("job-1", progress.JobID);
                Assert.AreEqual(RemoteUpdateJobState.Downloading, progress.State);
                Assert.AreEqual(25D, progress.ProgressPercent);
                Assert.IsTrue(progress.CanCancel);

                Assert.IsNotNull(completion);
                Assert.AreEqual(progress.JobID, completion.JobID);
                Assert.AreEqual(RemoteUpdateJobState.Completed, completion.State);
                Assert.AreEqual(100D, completion.ProgressPercent);
                Assert.AreEqual("1.0.1", completion.CurrentVersion);
                Assert.AreEqual(string.Empty, completion.Message);
                Assert.IsTrue(completion.Repair);
                Assert.IsFalse(completion.CanCancel);
            }
            finally
            {
                root.Delete(true);
            }
        }

        #endregion
    }
}
