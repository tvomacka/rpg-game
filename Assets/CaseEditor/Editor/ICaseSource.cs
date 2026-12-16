using System.Collections.Generic;

namespace CaseEditor
{
    /// <summary>
    /// How a game gives its cases to the case report. A game implements it in its own editor code, reading its own data
    /// into a <see cref="CaseModel"/>; the window finds every implementation by itself (it needs a constructor without
    /// arguments). This is the only place the tool meets a game.
    /// </summary>
    public interface ICaseSource
    {
        /// <summary>The cases it can load, as (id, title) pairs.</summary>
        IEnumerable<(string Id, string Title)> Cases();

        CaseModel Load(string id);
    }
}
