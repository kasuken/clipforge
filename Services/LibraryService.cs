using System.IO;
using System.IO.Compression;
using System.Text.Json;
using ClipForge.Models;
using ClipForge.Helpers;
using ImageMagick;

namespace ClipForge.Services;

/// <summary>
/// Service for managing the local recording library.
/// Saves recordings to disk in raw format for fast save/load and provides retrieval/deletion capabilities.
/// </summary>
public class LibraryService
{
    private const string LibraryFolderName = "ClipForge";
    private const string RecordingsFolderName = "Recordings";
    private const string MetadataFileName = "metadata.json";
    private const string ThumbnailFileName = "thumbnail.png";
    private const string FramesFileName = "frames.bin";
    
    private readonly string _libraryPath;
    private readonly JsonSerializerOptions _jsonOptions;
    
    public event EventHandler<int>? SaveProgressChanged;
    
    public LibraryService()
    {
        // Store in user's local app data folder
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _libraryPath = Path.Combine(appData, LibraryFolderName, RecordingsFolderName);
        
        // Ensure library folder exists
        Directory.CreateDirectory(_libraryPath);
        
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };
    }
    
    /// <summary>
    /// Get the library storage path.
    /// </summary>
    public string LibraryPath => _libraryPath;
    
    /// <summary>
    /// Save a recording session to the library using fast raw binary format.
    /// </summary>
    public async Task<LibraryItem> SaveRecordingAsync(RecordingSession session, string projectId = "default", CancellationToken ct = default)
    {
        if (session.Frames.Count == 0)
            throw new InvalidOperationException("Cannot save empty recording");
        
        var id = Guid.NewGuid().ToString("N");
        var name = $"Recording_{session.StartTime:yyyyMMdd_HHmmss}";
        var recordingFolder = Path.Combine(_libraryPath, id);
        
        Directory.CreateDirectory(recordingFolder);
        
        try
        {
            // Save all frames to a single binary file (fast!)
            var framesPath = Path.Combine(recordingFolder, FramesFileName);
            await SaveFramesBinaryAsync(session.Frames, framesPath, ct);
            SaveProgressChanged?.Invoke(this, 90);
            
            // Generate thumbnail from first frame (only PNG conversion needed)
            var thumbnailPath = Path.Combine(recordingFolder, ThumbnailFileName);
            await GenerateThumbnailAsync(session.Frames[0], thumbnailPath, ct);
            SaveProgressChanged?.Invoke(this, 95);
            
            // Save metadata with project ID
            var metadata = LibraryMetadata.FromSession(session, id, name, projectId);
            var metadataPath = Path.Combine(recordingFolder, MetadataFileName);
            var json = JsonSerializer.Serialize(metadata, _jsonOptions);
            await File.WriteAllTextAsync(metadataPath, json, ct);
            SaveProgressChanged?.Invoke(this, 100);
            
            return metadata.ToLibraryItem(recordingFolder, thumbnailPath);
        }
        catch
        {
            // Cleanup on failure
            try { Directory.Delete(recordingFolder, true); } catch { }
            throw;
        }
    }
    
    /// <summary>
    /// Save frames to a single binary file with GZip compression.
    /// Format: [frameCount][frame1Header][frame1Data][frame2Header][frame2Data]...
    /// Header: [width:int][height:int][stride:int][timestampMs:double][dataLength:int]
    /// </summary>
    private async Task SaveFramesBinaryAsync(List<RecordingFrame> frames, string path, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            using var fileStream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 65536);
            using var gzip = new GZipStream(fileStream, CompressionLevel.Fastest);
            using var writer = new BinaryWriter(gzip);
            
            // Write frame count
            writer.Write(frames.Count);
            
            for (int i = 0; i < frames.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                
                var frame = frames[i];
                
                // Write frame header
                writer.Write(frame.Width);
                writer.Write(frame.Height);
                writer.Write(frame.Stride);
                writer.Write(frame.Timestamp.TotalMilliseconds);
                writer.Write(frame.ImageData.Length);
                
                // Write raw frame data
                writer.Write(frame.ImageData);
                
                // Report progress periodically
                if (i % 10 == 0)
                {
                    SaveProgressChanged?.Invoke(this, (int)((i + 1.0) / frames.Count * 85));
                }
            }
        }, ct);
    }
    
    /// <summary>
    /// Load all recordings from the library.
    /// </summary>
    public async Task<List<LibraryItem>> LoadLibraryAsync(CancellationToken ct = default)
    {
        var items = new List<LibraryItem>();
        
        if (!Directory.Exists(_libraryPath))
            return items;
        
        foreach (var folder in Directory.GetDirectories(_libraryPath))
        {
            ct.ThrowIfCancellationRequested();
            
            var metadataPath = Path.Combine(folder, MetadataFileName);
            var thumbnailPath = Path.Combine(folder, ThumbnailFileName);
            
            if (!File.Exists(metadataPath))
                continue;
            
            try
            {
                var json = await File.ReadAllTextAsync(metadataPath, ct);
                var metadata = JsonSerializer.Deserialize<LibraryMetadata>(json, _jsonOptions);
                
                if (metadata != null)
                {
                    items.Add(metadata.ToLibraryItem(folder, thumbnailPath));
                }
            }
            catch
            {
                // Skip corrupted entries
            }
        }
        
        // Sort by created date, newest first
        return items.OrderByDescending(i => i.CreatedAt).ToList();
    }
    
    /// <summary>
    /// Load a recording session from the library.
    /// </summary>
    public async Task<RecordingSession?> LoadRecordingAsync(LibraryItem item, IProgress<int>? progress = null, CancellationToken ct = default)
    {
        // Try new binary format first
        var framesPath = Path.Combine(item.FolderPath, FramesFileName);
        if (File.Exists(framesPath))
        {
            return await LoadFramesBinaryAsync(item, framesPath, progress, ct);
        }
        
        // Fall back to old PNG format for backwards compatibility
        return await LoadFramesLegacyAsync(item, progress, ct);
    }
    
    /// <summary>
    /// Load frames from binary format.
    /// </summary>
    private async Task<RecordingSession?> LoadFramesBinaryAsync(LibraryItem item, string framesPath, IProgress<int>? progress, CancellationToken ct)
    {
        return await Task.Run(() =>
        {
            var session = new RecordingSession
            {
                StartTime = item.CreatedAt,
                EndTime = item.CreatedAt.Add(item.Duration),
                FrameRate = item.FrameRate,
                Mode = item.CaptureMode
            };
            
            using var fileStream = new FileStream(framesPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
            using var gzip = new GZipStream(fileStream, CompressionMode.Decompress);
            using var reader = new BinaryReader(gzip);
            
            int frameCount = reader.ReadInt32();
            
            for (int i = 0; i < frameCount; i++)
            {
                ct.ThrowIfCancellationRequested();
                
                // Read frame header
                int width = reader.ReadInt32();
                int height = reader.ReadInt32();
                int stride = reader.ReadInt32();
                double timestampMs = reader.ReadDouble();
                int dataLength = reader.ReadInt32();
                
                // Read raw frame data
                byte[] imageData = reader.ReadBytes(dataLength);
                
                session.Frames.Add(new RecordingFrame
                {
                    Width = width,
                    Height = height,
                    Stride = stride,
                    Timestamp = TimeSpan.FromMilliseconds(timestampMs),
                    ImageData = imageData
                });
                
                if (i % 10 == 0)
                {
                    progress?.Report((int)((i + 1.0) / frameCount * 100));
                }
            }
            
            progress?.Report(100);
            return session;
        }, ct);
    }
    
    /// <summary>
    /// Load frames from legacy PNG format (for backwards compatibility).
    /// </summary>
    private async Task<RecordingSession?> LoadFramesLegacyAsync(LibraryItem item, IProgress<int>? progress, CancellationToken ct)
    {
        var framesFolder = Path.Combine(item.FolderPath, "frames");
        
        if (!Directory.Exists(framesFolder))
            return null;
        
        var frameFiles = Directory.GetFiles(framesFolder, "frame_*.png")
            .OrderBy(f => f)
            .ToList();
        
        if (frameFiles.Count == 0)
            return null;
        
        var session = new RecordingSession
        {
            StartTime = item.CreatedAt,
            EndTime = item.CreatedAt.Add(item.Duration),
            FrameRate = item.FrameRate,
            Mode = item.CaptureMode
        };
        
        for (int i = 0; i < frameFiles.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            
            var frame = await LoadFrameLegacyAsync(frameFiles[i], ct);
            if (frame != null)
            {
                frame.Timestamp = TimeSpan.FromMilliseconds(i * (1000.0 / item.FrameRate));
                session.Frames.Add(frame);
            }
            
            progress?.Report((int)((i + 1.0) / frameFiles.Count * 100));
        }
        
        return session;
    }
    
    private async Task<RecordingFrame?> LoadFrameLegacyAsync(string path, CancellationToken ct)
    {
        return await Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            
            using var image = new MagickImage(path);
            image.Format = MagickFormat.Bgra;
            var pixels = image.ToByteArray(MagickFormat.Bgra);
            
            if (pixels == null)
                return null;
            
            return new RecordingFrame
            {
                ImageData = pixels,
                Width = (int)image.Width,
                Height = (int)image.Height,
                Stride = (int)image.Width * 4
            };
        }, ct);
    }
    
    /// <summary>
    /// Delete a recording from the library.
    /// </summary>
    public void DeleteRecording(LibraryItem item)
    {
        if (Directory.Exists(item.FolderPath))
        {
            Directory.Delete(item.FolderPath, true);
        }
    }
    
    /// <summary>
    /// Rename a recording in the library.
    /// </summary>
    public async Task RenameRecordingAsync(LibraryItem item, string newName, CancellationToken ct = default)
    {
        var metadataPath = Path.Combine(item.FolderPath, MetadataFileName);
        
        if (!File.Exists(metadataPath))
            return;
        
        var json = await File.ReadAllTextAsync(metadataPath, ct);
        var metadata = JsonSerializer.Deserialize<LibraryMetadata>(json, _jsonOptions);
        
        if (metadata != null)
        {
            metadata.Name = newName;
            json = JsonSerializer.Serialize(metadata, _jsonOptions);
            await File.WriteAllTextAsync(metadataPath, json, ct);
            item.Name = newName;
        }
    }
    
    /// <summary>
    /// Move a recording to a different project.
    /// </summary>
    public async Task MoveToProjectAsync(LibraryItem item, string projectId, CancellationToken ct = default)
    {
        var metadataPath = Path.Combine(item.FolderPath, MetadataFileName);
        
        if (!File.Exists(metadataPath))
            return;
        
        var json = await File.ReadAllTextAsync(metadataPath, ct);
        var metadata = JsonSerializer.Deserialize<LibraryMetadata>(json, _jsonOptions);
        
        if (metadata != null)
        {
            metadata.ProjectId = projectId;
            json = JsonSerializer.Serialize(metadata, _jsonOptions);
            await File.WriteAllTextAsync(metadataPath, json, ct);
            item.ProjectId = projectId;
        }
    }
    
    /// <summary>
    /// Generate a small thumbnail PNG for the library preview.
    /// </summary>
    private async Task GenerateThumbnailAsync(RecordingFrame frame, string path, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            
            var settings = ImageHelpers.CreateMagickReadSettings(frame.Width, frame.Height);
            
            using var image = new MagickImage(frame.ImageData, settings);
            
            // Resize to thumbnail (max 320px on longest edge)
            var geometry = new MagickGeometry(320, 320)
            {
                IgnoreAspectRatio = false
            };
            image.Resize(geometry);
            image.Quality = 85;
            image.Write(path, MagickFormat.Png);
        }, ct);
    }
}
