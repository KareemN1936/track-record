using System.Globalization;
using TrackRecord.Settings;

namespace TrackRecord.Study;

/// <summary>
/// Owns the study book and keeps it on this PC, in one file for the sessions and a small one for the desk. The session
/// that is running has a file of its own, so it can be saved after every song and survives a crash or an empty battery.
/// The last days are kept as copies: losing months of sessions is the one thing nobody forgives.
/// </summary>
public sealed class StudyStore
{
    private const int MostCopies = 7;
    private const string CopyName = "yyyy-MM-dd";

    private readonly string _folder;
    private readonly TimeProvider _time;
    private readonly JsonFile<StudyArchive> _pages;
    private readonly JsonFile<StudyArchive> _desk;
    private readonly JsonFile<StudySession> _running;

    /// <summary>Everything, while something else holds the file for the sessions. The next save or the next start brings it home.</summary>
    private readonly JsonFile<StudyArchive> _waiting;
    private bool _isWaiting;
    private bool _isUnsaved;

    /// <summary>The file of the running session holds one that is over and could not be saved anywhere else.</summary>
    private bool _isRunningOver;
    private string? _trouble;
    private bool _hasRecovered;

    /// <summary>Whether the state of the desk is known, or only made up because its file could not be read.</summary>
    private bool _knowsDesk;

    public StudyStore(string folder, TimeProvider? time = null)
    {
        _folder = folder;
        _time = time ?? TimeProvider.System;
        _pages = Open(PagesPath);
        _desk = Open(Path.Combine(folder, "desk.json"));
        _running = new JsonFile<StudySession>(Path.Combine(folder, "session.json"), StudyJson.Default.StudySession);
        _waiting = Open(Path.Combine(folder, "pages.waiting.json"));
        IsNew = !File.Exists(PagesPath) && !File.Exists(Path.Combine(folder, "desk.json"));
        Book = Load();
        FetchWaiting();
        Recover();
    }

    public StudyBook Book { get; private set; }

    /// <summary>True when there was no book at the start.</summary>
    public bool IsNew { get; }

    /// <summary>What to tell the user if the sessions could not be read or saved, or null if all is well.</summary>
    public string? Trouble => _isUnsaved && !_isWaiting ? "Your sessions cannot be saved right now. Is the disk full?" : _trouble;

    /// <summary>A second place for a copy after every session, or null. To begin with one, use <see cref="StartCopying"/>.</summary>
    public string? CopyTo { get; set; }

    private string PagesPath => Path.Combine(_folder, "pages.json");

    private string CopiesPath => Path.Combine(_folder, "copies");

    public void Change(StudyBook book)
    {
        var hasNewPages = !ReferenceEquals(book.Sessions, Book.Sessions);
        Book = book;
        Save(hasNewPages);
    }

    public void SaveRunning(StudySession session)
    {
        Recover();
        if (_isUnsaved)
        {
            Save();
        }

        _running.Write(session);
        _isRunningOver = false;
    }

    /// <summary>Puts a session that is over into the book.</summary>
    public void Keep(StudySession session)
    {
        Recover();
        Book = Book.With(session);
        if (Save())
        {
            _running.Delete();
        }
        else
        {
            // The next start finds it here.
            _running.Write(session);
            _isRunningOver = true;
        }
    }

    /// <summary>Writes everything into one file, for another PC or a safe place.</summary>
    /// <returns>Whether all of it is safely there. A copy of half the book would be a trap.</returns>
    public bool SaveCopy(string path)
    {
        CatchUp();
        return !_pages.IsUnreadable && Open(path).Write(StudyArchive.Of(Book));
    }

    /// <summary>
    /// Keeps a second copy from now on. One that is there already may be all that is left from another installation, so
    /// an empty book takes it over and any other book keeps it beside the new one.
    /// </summary>
    /// <returns>False if that is not possible now. Then nothing has been touched.</returns>
    public bool StartCopying(string path)
    {
        var isTakenOver = Book.Sessions.Count == 0 && BringBack(path) is not null;
        if ((File.Exists(path) && !isTakenOver && !KeepBeside(path)) || !SaveCopy(path))
        {
            return false;
        }

        CopyTo = path;
        return true;
    }

    /// <summary>Copies a file to a name of its own next to it, without replacing any other.</summary>
    private static bool KeepBeside(string path)
    {
        try
        {
            var day = File.GetLastWriteTime(path).ToString(CopyName, CultureInfo.InvariantCulture);
            var beside = Path.ChangeExtension(path, day + ".json");
            for (var number = 2; File.Exists(beside); number++)
            {
                beside = Path.ChangeExtension(path, $"{day} ({number}).json");
            }

            File.Copy(path, beside);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Adds what is in a copy to what is here. Nothing that is here now is lost or changed.</summary>
    /// <returns>How many sessions came back, or null if the file is not a copy.</returns>
    public int? BringBack(string path)
    {
        CatchUp();
        if (Open(path).Peek() is not { IsStudyBook: true } copy)
        {
            return null;
        }

        var before = Book.Sessions.Count;
        var isEmpty = before == 0 && Book.Subjects.Count == 0;
        var old = copy.ToBook();
        Change(isEmpty ? old : Book.Adding(old));
        return Book.Sessions.Count - before;
    }

    private static JsonFile<StudyArchive> Open(string path) => new(path, StudyJson.Default.StudyArchive);

    private StudyBook Load()
    {
        var desk = _desk.Read();
        _knowsDesk = desk is not null;
        if (_pages.Read() is { } pages)
        {
            _knowsDesk = !_desk.IsUnreadable;
            return pages.ToBook(desk);
        }

        if (_pages.IsUnreadable)
        {
            return new StudyArchive().ToBook(desk);
        }

        foreach (var path in Copies())
        {
            if (Open(path).Peek() is { IsStudyBook: true } copy)
            {
                var day = DateOnly.TryParseExact(
                    Path.GetFileNameWithoutExtension(path),
                    CopyName,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var date
                )
                    ? date.ToString(" 'of' d MMMM", CultureInfo.InvariantCulture)
                    : string.Empty;
                _trouble = $"Your sessions could not be read. This is the copy{day}.";
                var book = copy.ToBook(desk);
                _pages.Write(StudyArchive.Of(book));
                return book;
            }
        }

        _trouble = _pages.IsDamaged ? "Your sessions could not be read. The file is kept as pages.json.damaged." : null;
        return new StudyArchive().ToBook(desk);
    }

    /// <summary>The last time the app ran, something held the file until the end.</summary>
    private void FetchWaiting()
    {
        if (_waiting.Read() is not { IsStudyBook: true } archive)
        {
            return;
        }

        Book = Book.With(archive.ToBook()) with { Chosen = Book.Chosen };
        _isWaiting = true;
        Save();
    }

    /// <summary>Something held a file at the start. Joins what it has with what happened since.</summary>
    public void CatchUp()
    {
        if (!_pages.IsUnreadable && !_desk.IsUnreadable)
        {
            return;
        }

        var desk = _knowsDesk ? StudyArchive.OfDesk(Book) : _desk.Read();
        var pages = _pages.IsUnreadable ? _pages.Read() : null;
        if (pages is not null || desk is not null)
        {
            Book = (pages ?? new StudyArchive()).ToBook(desk).With(Book);
            _isUnsaved = true;
            _knowsDesk = true;
        }
    }

    private bool Save(bool hasNewPages = true)
    {
        CatchUp();

        // A desk that was only made up must not take the place of the real one.
        var isDeskSaved = (_knowsDesk || !_pages.IsUnreadable) && _desk.Write(StudyArchive.OfDesk(Book));
        if (!hasNewPages && !_isUnsaved)
        {
            return isDeskSaved;
        }

        var archive = StudyArchive.Of(Book);
        _isUnsaved = !_pages.Write(archive);
        if (_isUnsaved)
        {
            _isWaiting = _waiting.Write(archive);
            return _isWaiting;
        }

        if (_isWaiting)
        {
            _waiting.Delete();
            _isWaiting = false;
        }

        if (_isRunningOver)
        {
            // Otherwise it would come back at the next start, even if the user has deleted it by then.
            _running.Delete();
            _isRunningOver = false;
        }

        Copy();
        return true;
    }

    private void Copy() =>
        Try(() =>
        {
            Directory.CreateDirectory(CopiesPath);
            File.Copy(
                PagesPath,
                Path.Combine(CopiesPath, _time.GetLocalNow().ToString(CopyName, CultureInfo.InvariantCulture) + ".json"),
                overwrite: true
            );
            foreach (var old in Copies().Skip(MostCopies))
            {
                File.Delete(old);
            }

            if (CopyTo is { } path)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.Copy(PagesPath, path, overwrite: true);
            }
        });

    /// <summary>The copies, the newest first.</summary>
    private IEnumerable<string> Copies() =>
        Directory.Exists(CopiesPath) ? Directory.GetFiles(CopiesPath, "????-??-??.json").OrderDescending(StringComparer.Ordinal) : [];

    /// <summary>A copy that fails must never stand in the way of the sessions themselves.</summary>
    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The next session tries again.
        }
    }

    /// <summary>Looks for a session that was running when the app or the PC stopped.</summary>
    private void Recover()
    {
        if (_hasRecovered)
        {
            return;
        }

        var unfinished = _running.Read();
        if (_running.IsUnreadable)
        {
            return;
        }

        _hasRecovered = true;
        if (unfinished is not { Tabs: not null })
        {
            return;
        }

        // The book may already have a longer version, if only the removal of this file had failed.
        if (!Book.Sessions.Any(kept => kept.Started == unfinished.Started && kept.Length >= unfinished.Length))
        {
            Book = Book.With(unfinished).Checked();
            if (!Save())
            {
                return;
            }
        }

        _running.Delete();
    }
}
