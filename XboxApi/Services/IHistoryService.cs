using XboxApi.Models;

namespace XboxApi.Services;

/// <summary>
/// Interface for the record of who played what, and when
/// </summary>
public interface IHistoryService
{
    /// <summary>
    /// Records who is playing at one moment, extending sessions already under way
    /// </summary>
    /// <param name="members">Family members as just read from Xbox Live</param>
    /// <param name="at">When they were read</param>
    void Record(IEnumerable<FamilyMemberStatus> members, DateTimeOffset at);

    /// <summary>
    /// Gets the sessions that ended after a given time
    /// </summary>
    /// <param name="since">The earliest end time to include</param>
    /// <returns>Matching sessions, newest first</returns>
    List<PlaySession> GetSessions(DateTimeOffset since);

    /// <summary>
    /// Writes the history to disk if it has changed
    /// </summary>
    void Save();
}
