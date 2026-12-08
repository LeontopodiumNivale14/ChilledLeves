using ECommons.Configuration;
using ECommons.Logging;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ChilledLeves.Config_Files
{
    /// <summary>
    /// Config saving that never blocks the game thread on disk I/O. <br></br>
    /// Serializing happens on the game thread (the UI and the scheduler mutate the config there, so serializing anywhere else
    /// can throw "collection was modified" or write a half-updated file). Only the file write goes to a background thread.
    /// </summary>
    public static class EzConfigExtensions
    {
        private static readonly object _debounceLock = new();
        private static readonly object _writeLock = new();
        private static CancellationTokenSource? _saveCts;

        // Each snapshot gets a number, so if two background writes finish out of order an older one never overwrites a newer one
        private static long _latestSnapshot;
        private static long _writtenSnapshot;

        /// <summary>
        /// Serializes now, writes the file in the background. Call from the game thread.
        /// </summary>
        public static void SaveNow() => Save(writeAsync: true);

        /// <summary>
        /// Serializes and writes on the calling thread. Used on dispose so a pending save isn't lost.
        /// </summary>
        public static void SaveBlocking() => Save(writeAsync: false);

        /// <summary>
        /// Kept for older callers. Hops to the game thread to serialize, then writes in the background.
        /// </summary>
        public static Task SaveAsync() => Svc.Framework.RunOnFrameworkThread(SaveNow);

        /// <summary>
        /// Groups rapid changes (sliders, typing, drag + drop) into one save, <paramref name="delayMs"/> after the last change.
        /// </summary>
        public static void SaveDebounced(int delayMs = 500)
        {
            lock (_debounceLock)
            {
                _saveCts?.Cancel();
                _saveCts = new CancellationTokenSource();
                var cts = _saveCts;

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(delayMs, cts.Token).ConfigureAwait(false);
                        await Svc.Framework.RunOnFrameworkThread(() =>
                        {
                            if (!cts.IsCancellationRequested)
                                SaveNow();
                        }).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        // Newer save cancelled this one
                    }
                    catch (Exception ex)
                    {
                        PluginLog.Error($"Failed to save EzConfig: {ex}");
                    }
                });
            }
        }

        /// <summary>
        /// If a debounced save is still waiting, cancel it and save right now on this thread. Call on dispose.
        /// </summary>
        public static void FlushPendingSave()
        {
            bool pending;
            lock (_debounceLock)
            {
                pending = _saveCts != null && !_saveCts.IsCancellationRequested;
                _saveCts?.Cancel();
                _saveCts = null;
            }

            // Also covers a background write that hasn't hit the disk yet, the blocking write supersedes it
            if (pending || Interlocked.Read(ref _writtenSnapshot) < Interlocked.Read(ref _latestSnapshot))
                SaveBlocking();
        }

        private static void Save(bool writeAsync)
        {
            var config = EzConfig.Config;
            if (config == null)
                return;

            var factory = EzConfig.DefaultSerializationFactory;
            if (factory.IsBinary)
            {
                // Not used by this plugin, but don't silently skip saving if it ever changes
                EzConfig.Save();
                return;
            }

            try
            {
                var data = factory.Serialize(config, true) ?? throw new NullReferenceException("Config serialized to null");
                var path = Path.Combine(EzConfig.GetPluginConfigDirectory(), factory.DefaultConfigFileName);
                var snapshot = Interlocked.Increment(ref _latestSnapshot);

                if (writeAsync)
                    _ = Task.Run(() => Write(factory, path, data, snapshot));
                else
                    Write(factory, path, data, snapshot);
            }
            catch (Exception ex)
            {
                PluginLog.Error($"Failed to save EzConfig \n{ex}");
            }
        }

        private static void Write(ISerializationFactory factory, string path, string data, long snapshot)
        {
            try
            {
                lock (_writeLock)
                {
                    if (snapshot <= _writtenSnapshot)
                        return; // a newer snapshot is already on disk

                    factory.WriteFile(path, data);
                    Interlocked.Exchange(ref _writtenSnapshot, snapshot);
                }
            }
            catch (Exception ex)
            {
                PluginLog.Error($"Failed to write EzConfig to disk \n{ex}");
            }
        }
    }
}
