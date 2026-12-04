// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Service.Configuration;
using BlackSharp.HardwareMonitor.Service.Interop.Linux.Native;
using BlackSharp.HardwareMonitor.Service.Interop.Linux.Structures;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Text;

namespace BlackSharp.HardwareMonitor.Service.Tests
{
    /// <summary>
    /// Verifies descriptor-relative configuration policy with synthetic inode metadata.
    /// </summary>
    [TestClass]
    public sealed class LinuxConfigurationFilePolicyTests
    {
        #region Public

        /// <summary>
        /// Verifies that configuration is published through a private inode with the selected owner.
        /// </summary>
        /// <param name="useDirectoryOwner">Whether the parent owner replaces the previous file owner.</param>
        /// <param name="expectedOwner">The expected owner passed to the native operation.</param>
        [TestMethod]
        [DataRow(false, 123U)]
        [DataRow(true, 456U)]
        public void PublicationKeepsOwnershipAndPrivateMode(bool useDirectoryOwner, uint expectedOwner)
        {
            // Arrange
            using var operations = new SimulatedOperations();
            var files            = new LinuxConfigurationFile(operations);

            File.WriteAllText(operations.ConfigurationPath, "old content");

            // Act
            files.Write(operations.ConfigurationPath, "updated λ", useDirectoryOwner);

            // Assert
            Assert.AreEqual(expectedOwner, operations.AssignedOwner);
            Assert.AreEqual(LibC.PrivateFileMode, operations.AssignedMode);
            Assert.AreEqual(1, operations.PublishCount);
            Assert.HasCount(2, operations.Removals);
            Assert.AreEqual(LibC.RemoveDirectory, operations.Removals[1]);
            CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("updated λ"), File.ReadAllBytes(operations.ConfigurationPath));
        }

        /// <summary>
        /// Verifies that failure to secure the staged file prevents it from replacing published data.
        /// </summary>
        /// <param name="rejectOwner">When true, rejects the ownership change. Otherwise rejects the permission change.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void PermissionFailureRemovesStagingWithoutReplacingConfiguration(bool rejectOwner)
        {
            // Arrange
            using var operations = new SimulatedOperations
            {
                OwnerError = rejectOwner ? 13 : 0,
                ModeError  = rejectOwner ? 0 : 13,
            };
            var files = new LinuxConfigurationFile(operations);

            File.WriteAllText(operations.ConfigurationPath, "original");

            // Act
            var failure = Assert.ThrowsExactly<IOException>(() => files.Write(operations.ConfigurationPath, "discarded"));

            // Assert
            Assert.AreEqual(13, ((Win32Exception)failure.InnerException).NativeErrorCode);
            Assert.AreEqual("original", File.ReadAllText(operations.ConfigurationPath));
            Assert.AreEqual(0, operations.PublishCount);
            Assert.HasCount(2, operations.Removals);
            Assert.IsFalse(File.Exists(operations.StagePath));
        }

        /// <summary>
        /// Verifies that a non-private staging directory is rejected before an output file is created.
        /// </summary>
        [TestMethod]
        public void SharedStagingDirectoryNeverReceivesConfiguration()
        {
            // Arrange
            using var operations = new SimulatedOperations { SharedStage = true };
            var files            = new LinuxConfigurationFile(operations);

            // Act
            var failure = Assert.ThrowsExactly<IOException>(() => files.Write(operations.ConfigurationPath, "private"));

            // Assert
            Assert.Contains("private to the effective user", failure.Message);
            Assert.AreEqual(0, operations.PublishCount);
            Assert.AreEqual(0, operations.StageOpenCount);
            CollectionAssert.AreEqual(new[] { LibC.RemoveDirectory }, operations.Removals);
        }

        /// <summary>
        /// Checks that ownership updates reject files with multiple hard links.
        /// Reading an inaccessible file reports the native error code.
        /// </summary>
        [TestMethod]
        public void ReadsRequireOneHardLinkAndDoNotTreatPermissionErrorsAsMissingFiles()
        {
            // Arrange
            using var operations = new SimulatedOperations();
            var files            = new LinuxConfigurationFile(operations);

            // Act and assert
            Assert.IsNull(files.Read(operations.ConfigurationPath));

            File.WriteAllText(operations.ConfigurationPath, "saved settings");

            Assert.AreEqual("saved settings", files.Read(operations.ConfigurationPath));

            operations.ExistingLinkCount = 2;

            var linked = Assert.ThrowsExactly<IOException>(() => files.EnsureLocalDataFileOwnership(operations.ConfigurationPath));

            Assert.Contains("exactly one hard link", linked.Message);
            Assert.IsNull(operations.AssignedMode);

            operations.OpenFileError = 13;

            var inaccessible = Assert.ThrowsExactly<IOException>(() => files.Read(operations.ConfigurationPath));

            Assert.AreEqual(13, ((Win32Exception)inaccessible.InnerException).NativeErrorCode);
        }

        /// <summary>
        /// Verifies that a missing component is opened again if another process creates it first.
        /// </summary>
        [TestMethod]
        public void DirectoryCreationRaceRetriesThePinnedOpen()
        {
            // Arrange
            using var operations = new SimulatedOperations { MissingDirectoryOnce = true };
            var files            = new LinuxConfigurationFile(operations);

            // Act
            var owner = files.GetDirectoryOwner(Path.GetDirectoryName(operations.ConfigurationPath));

            // Assert
            Assert.AreEqual(456U, owner);
            Assert.AreEqual(1, operations.DirectoryCreateCount);
        }

        /// <summary>
        /// Verifies that a failed atomic replacement retains the old settings and cleans up the temporary file.
        /// </summary>
        [TestMethod]
        public void FailedPublicationCleansUpTheUnpublishedFile()
        {
            // Arrange
            using var operations = new SimulatedOperations { PublishError = 18 };
            var files            = new LinuxConfigurationFile(operations);

            File.WriteAllText(operations.ConfigurationPath, "previous version");

            // Act
            var failure = Assert.ThrowsExactly<IOException>(() => files.Write(operations.ConfigurationPath, "updated version"));

            // Assert
            Assert.AreEqual(18, ((Win32Exception)failure.InnerException).NativeErrorCode);
            Assert.AreEqual("previous version", File.ReadAllText(operations.ConfigurationPath));
            Assert.IsFalse(File.Exists(operations.StagePath));
            Assert.AreEqual(1, operations.StageOpenCount);
            Assert.AreEqual(0, operations.PublishCount);
            CollectionAssert.AreEqual(new[] { 0, LibC.RemoveDirectory }, operations.Removals);
        }

        /// <summary>
        /// Verifies that a failed temporary-file open removes the staging directory. No configuration file is published.
        /// </summary>
        [TestMethod]
        public void FailedTemporaryOpenRemovesOnlyTheStagingDirectory()
        {
            // Arrange
            using var operations = new SimulatedOperations { TemporaryOpenError = 13 };
            var files            = new LinuxConfigurationFile(operations);

            // Act
            var failure = Assert.ThrowsExactly<IOException>(() => files.Write(operations.ConfigurationPath, "not published"));

            // Assert
            Assert.AreEqual(13, ((Win32Exception)failure.InnerException).NativeErrorCode);
            Assert.AreEqual(0, operations.PublishCount);
            Assert.IsFalse(File.Exists(operations.ConfigurationPath));
            CollectionAssert.AreEqual(new[] { LibC.RemoveDirectory }, operations.Removals);
        }

        /// <summary>
        /// Verifies that a local data file adopts the pinned parent directory's owner and private mode.
        /// </summary>
        [TestMethod]
        public void LocalDataOwnerIsRestoredFromTheParentDirectory()
        {
            // Arrange
            using var operations = new SimulatedOperations();
            var files            = new LinuxConfigurationFile(operations);

            File.WriteAllText(operations.ConfigurationPath, "local data");

            // Act
            files.EnsureLocalDataFileOwnership(operations.ConfigurationPath);

            // Assert
            Assert.AreEqual(456U, operations.AssignedOwner);
            Assert.AreEqual(LibC.PrivateFileMode, operations.AssignedMode);
            Assert.AreEqual("local data", File.ReadAllText(operations.ConfigurationPath));
            Assert.AreEqual(0, operations.PublishCount);
        }

        /// <summary>
        /// Verifies the service settings round trip through descriptor-relative persistence.
        /// </summary>
        [TestMethod]
        public void OptionsLoadAndSaveUseTheSameProtectedFileService()
        {
            // Arrange
            using var operations = new SimulatedOperations();
            var files            = new LinuxConfigurationFile(operations);

            File.WriteAllText(operations.ConfigurationPath, "{\"Port\":24567,\"Language\":\"fi-FI\"}");

            // Act
            var options = HardwareMonitorServiceOptionsFilePersistence.Load(operations.ConfigurationPath, files);

            HardwareMonitorServiceOptionsFilePersistence.EnsureLocalDataFileOwnership(operations.ConfigurationPath, files);

            // Assert
            Assert.AreEqual(24567, options.Port);
            Assert.AreEqual("fi-FI", options.Language);
            Assert.AreEqual(operations.ConfigurationPath, options.ConfigurationPath);
            Assert.AreEqual(1, operations.PublishCount);
            Assert.AreEqual(456U, operations.AssignedOwner);
            Assert.AreEqual(LibC.PrivateFileMode, operations.AssignedMode);
        }

        /// <summary>
        /// Verifies that an invalid account resolves to the pinned directory owner.
        /// </summary>
        /// <param name="suppliedAccount">The supplied UID text.</param>
        /// <param name="expectedAccount">The resulting UID text.</param>
        [TestMethod]
        [DataRow("001500", "1500")]
        [DataRow("1500 user", "456")]
        public void LocalAccountSelectionAcceptsOnlyADecimalUID(string suppliedAccount, string expectedAccount)
        {
            // Arrange
            using var operations = new SimulatedOperations();
            var files            = new LinuxConfigurationFile(operations);
            var directory        = Path.GetDirectoryName(operations.ConfigurationPath);

            // Act
            var account = Program.ResolveLinuxLocalClient(suppliedAccount, directory, files);

            // Assert
            Assert.AreEqual(expectedAccount, account);
            Assert.AreEqual(0, operations.PublishCount);
        }

        /// <summary>
        /// Verifies that cleanup does not remove a staging directory that the process could not create.
        /// </summary>
        [TestMethod]
        public void StagingCreationFailureDoesNotRemoveAnUnownedDirectory()
        {
            // Arrange
            using var operations = new SimulatedOperations { StagingCreateError = 13 };
            var files            = new LinuxConfigurationFile(operations);

            // Act
            var failure = Assert.ThrowsExactly<IOException>(() => files.Write(operations.ConfigurationPath, "private"));

            // Assert
            Assert.AreEqual(13, ((Win32Exception)failure.InnerException).NativeErrorCode);
            Assert.AreEqual(0, operations.StageOpenCount);
            Assert.IsEmpty(operations.Removals);
        }

        /// <summary>
        /// Verifies fail-closed handling when a directory or inode cannot be validated.
        /// </summary>
        /// <param name="operation">The simulated operation that returns the error.</param>
        [TestMethod]
        [DataRow("root open")]
        [DataRow("parent open")]
        [DataRow("parent create")]
        [DataRow("stage open")]
        [DataRow("metadata")]
        public void NativeDirectoryAndMetadataErrorsPreventPublication(string operation)
        {
            // Arrange
            using var operations = new SimulatedOperations
            {
                MissingDirectoryOnce   = operation == "parent create",
                OpenRootError          = operation == "root open"     ? 13 : 0,
                ParentOpenError        = operation == "parent open"   ? 13 : 0,
                ParentCreateError      = operation == "parent create" ? 13 : 0,
                StageDirectoryError    = operation == "stage open"    ? 13 : 0,
                InodeMetadataError     = operation == "metadata"      ? 13 : 0,
            };

            var files = new LinuxConfigurationFile(operations);

            // Act
            var failure = Assert.ThrowsExactly<IOException>(() => files.Write(operations.ConfigurationPath, "private"));

            // Assert
            Assert.AreEqual(13, ((Win32Exception)failure.InnerException).NativeErrorCode);
            Assert.AreEqual(0, operations.StageOpenCount);
            Assert.AreEqual(0, operations.PublishCount);
            Assert.IsFalse(File.Exists(operations.ConfigurationPath));
            CollectionAssert.AreEqual(operation == "stage open" ? new[] { LibC.RemoveDirectory } : Array.Empty<int>(), operations.Removals);
        }

        /// <summary>
        /// Verifies that restoring ownership does not create an absent local data file.
        /// </summary>
        [TestMethod]
        public void OwnershipRestorationLeavesMissingFileUntouched()
        {
            // Arrange
            using var operations = new SimulatedOperations();
            var files            = new LinuxConfigurationFile(operations);

            // Act
            files.EnsureLocalDataFileOwnership(operations.ConfigurationPath);

            // Assert
            Assert.IsFalse(File.Exists(operations.ConfigurationPath));
            Assert.IsNull(operations.AssignedOwner);
            Assert.IsNull(operations.AssignedMode);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Simulates native handle operations. Uses private files for stream I/O.
        /// </summary>
        private sealed class SimulatedOperations : LinuxConfigurationFileOperations, IDisposable
        {
            #region Constructor

            /// <summary>
            /// Creates the isolated paths supported by this fixture.
            /// </summary>
            internal SimulatedOperations()
            {
                _directory        = Directory.CreateTempSubdirectory("mosaic-linux-file-").FullName;
                ConfigurationPath = Path.Combine(_directory, "config.json");
                StagePath         = Path.Combine(_directory, "staged-config.json");
            }

            #endregion

            #region Fields

            /// <summary>
            /// Owns the fixture's temporary file directory.
            /// </summary>
            private readonly string _directory;

            /// <summary>
            /// Maps simulated handles to the inode metadata returned by the native layer.
            /// </summary>
            private readonly Dictionary<SafeFileHandle, LinuxFileStatus> _status = new();

            #endregion

            #region Properties

            /// <summary>
            /// Gets the published configuration file path.
            /// </summary>
            internal string ConfigurationPath { get; }

            /// <summary>
            /// Gets the separate unpublished file path.
            /// </summary>
            internal string StagePath { get; }

            /// <summary>
            /// Gets or sets the simulated native owner-change error.
            /// </summary>
            internal int OwnerError { get; init; }

            /// <summary>
            /// Gets or sets the simulated native permission-change error.
            /// </summary>
            internal int ModeError { get; init; }

            /// <summary>
            /// Gets or sets the simulated native configuration-open error.
            /// </summary>
            internal int OpenFileError { get; set; }

            /// <summary>
            /// Gets the simulated error opening the root directory.
            /// </summary>
            internal int OpenRootError { get; init; }

            /// <summary>
            /// Gets the simulated error creating the staging directory.
            /// </summary>
            internal int StagingCreateError { get; init; }

            /// <summary>
            /// Gets the simulated error opening a parent component.
            /// </summary>
            internal int ParentOpenError { get; init; }

            /// <summary>
            /// Gets the simulated error creating a parent component.
            /// </summary>
            internal int ParentCreateError { get; init; }

            /// <summary>
            /// Gets the simulated error opening the created staging directory.
            /// </summary>
            internal int StageDirectoryError { get; init; }

            /// <summary>
            /// Gets the simulated error reading an inode's metadata.
            /// </summary>
            internal int InodeMetadataError { get; init; }

            /// <summary>
            /// Gets the simulated native error opening the temporary configuration file.
            /// </summary>
            internal int TemporaryOpenError { get; init; }

            /// <summary>
            /// Gets the simulated native rename error.
            /// </summary>
            internal int PublishError { get; init; }

            /// <summary>
            /// Gets or sets the link count for an existing configuration.
            /// </summary>
            internal ulong ExistingLinkCount { get; set; } = 1;

            /// <summary>
            /// Gets whether the staging directory has group permissions.
            /// </summary>
            internal bool SharedStage { get; init; }

            /// <summary>
            /// Gets or sets whether the next directory lookup reports a missing component.
            /// </summary>
            internal bool MissingDirectoryOnce { get; set; }

            /// <summary>
            /// Gets the flags for each requested removal in call order.
            /// </summary>
            internal List<int> Removals { get; } = new();

            /// <summary>
            /// Gets the owner applied to the staged file, if any.
            /// </summary>
            internal uint? AssignedOwner { get; private set; }

            /// <summary>
            /// Gets the mode applied to the file, if any.
            /// </summary>
            internal uint? AssignedMode { get; private set; }

            /// <summary>
            /// Gets the number of directory-creation requests.
            /// </summary>
            internal int DirectoryCreateCount { get; private set; }

            /// <summary>
            /// Gets the number of staged file creation requests.
            /// </summary>
            internal int StageOpenCount { get; private set; }

            /// <summary>
            /// Gets the number of successfully published configuration files.
            /// </summary>
            internal int PublishCount { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Dispose()
            {
                // Release all fixture handles, including handles already closed by the file service.
                foreach (var handle in _status.Keys)
                {
                    handle.Dispose();
                }

                Directory.Delete(_directory, true);
            }

            #endregion

            #region Internal

            /// <inheritdoc/>
            internal override int OpenRoot(int flags, out SafeFileHandle file)
            {
                Assert.AreEqual(LibC.NoFollow, flags & LibC.NoFollow);

                if (OpenRootError != 0)
                {
                    file = null;
                    return OpenRootError;
                }

                file = DirectoryHandle(456, LibC.PrivateDirectoryMode);

                return 0;
            }

            /// <inheritdoc/>
            internal override int OpenAt(SafeFileHandle directory, string name, int flags, uint mode, out SafeFileHandle file)
            {
                Assert.IsFalse(directory.IsClosed);
                Assert.AreEqual(LibC.NoFollow, flags & LibC.NoFollow);

                if ((flags & LibC.DirectoryFlag) != 0)
                {
                    if (MissingDirectoryOnce)
                    {
                        MissingDirectoryOnce = false;
                        file = null;

                        return LibC.NotFound;
                    }

                    var staging = name.EndsWith(".tmp", StringComparison.Ordinal);
                    var error   = staging ? StageDirectoryError : ParentOpenError;

                    if (error != 0)
                    {
                        file = null;
                        return error;
                    }

                    var permissions = staging && SharedStage
                        ? LibC.PrivateDirectoryMode | 0x10U
                        : LibC.PrivateDirectoryMode;

                    file = DirectoryHandle(staging ? GetEffectiveUserID() : 456, permissions);
                    return 0;
                }

                if ((flags & LibC.Exclusive) != 0)
                {
                    Assert.AreEqual(LibC.PrivateFileMode, mode);

                    if (TemporaryOpenError != 0)
                    {
                        file = null;
                        return TemporaryOpenError;
                    }

                    ++StageOpenCount;
                    file = File.OpenHandle(StagePath, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                    _status.Add(file, new LinuxFileStatus { Mode = LibC.RegularFileType, UserID = GetEffectiveUserID(), LinkCount = 1 });

                    return 0;
                }

                if (OpenFileError != 0)
                {
                    file = null;
                    return OpenFileError;
                }

                if (File.Exists(ConfigurationPath))
                {
                    file = File.OpenHandle(ConfigurationPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                }
                else
                {
                    file = null;
                    return LibC.NotFound;
                }

                _status.Add(file, new LinuxFileStatus { Mode = LibC.RegularFileType, UserID = 123, LinkCount = ExistingLinkCount });

                return 0;
            }

            /// <inheritdoc/>
            internal override int MakeDirectoryAt(SafeFileHandle directory, string name, uint mode)
            {
                Assert.AreEqual(LibC.PrivateDirectoryMode, mode);
                ++DirectoryCreateCount;

                return name.EndsWith(".tmp", StringComparison.Ordinal)
                    ? StagingCreateError
                    : ParentCreateError == 0 ? LibC.AlreadyExists : ParentCreateError;
            }

            /// <inheritdoc/>
            internal override int GetFileStatus(SafeFileHandle file, out LinuxFileStatus status)
            {
                Assert.IsFalse(file.IsClosed);
                status = _status[file];
                return InodeMetadataError;
            }

            /// <inheritdoc/>
            internal override uint GetEffectiveUserID()
            {
                return 701;
            }

            /// <inheritdoc/>
            internal override int ChangeOwner(SafeFileHandle file, uint userID, uint groupID)
            {
                Assert.IsFalse(file.IsClosed);
                AssignedOwner = userID;
                return OwnerError;
            }

            /// <inheritdoc/>
            internal override int ChangeMode(SafeFileHandle file, uint mode)
            {
                Assert.IsFalse(file.IsClosed);
                AssignedMode = mode;
                return ModeError;
            }

            /// <inheritdoc/>
            internal override int RenameAt(SafeFileHandle source, string sourceName, SafeFileHandle destination, string destinationName)
            {
                Assert.IsFalse(source.IsClosed);
                Assert.IsFalse(destination.IsClosed);
                Assert.AreEqual(Path.GetFileName(ConfigurationPath), destinationName);
                Assert.AreEqual(destinationName, sourceName);

                if (PublishError != 0)
                {
                    return PublishError;
                }

                File.Move(StagePath, ConfigurationPath, true);
                ++PublishCount;

                return 0;
            }

            /// <inheritdoc/>
            internal override void UnlinkAt(SafeFileHandle directory, string name, int flags)
            {
                Assert.IsFalse(directory.IsClosed);
                Removals.Add(flags);

                if (flags == 0)
                {
                    File.Delete(StagePath);
                }
            }

            #endregion

            #region Private

            /// <summary>
            /// Creates a non-owning synthetic directory handle and attaches its metadata.
            /// </summary>
            /// <param name="owner">The directory owner.</param>
            /// <param name="permissions">The directory permission bits.</param>
            /// <returns>The simulated directory handle.</returns>
            private SafeFileHandle DirectoryHandle(uint owner, uint permissions)
            {
                var handle = new SafeFileHandle((IntPtr)1, false);

                _status.Add(handle, new LinuxFileStatus { UserID = owner, Mode = permissions });

                return handle;
            }

            #endregion
        }

        #endregion
    }
}
