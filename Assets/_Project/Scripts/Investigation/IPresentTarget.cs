namespace RpgGame.Investigation
{
    /// <summary>
    /// Something a journal topic can be presented to: a person in conversation (#24) or an object's action menu (#30).
    /// The journal's Present buttons, the Conversations tab and drag and drop all go through it.
    /// </summary>
    public interface IPresentTarget
    {
        /// <summary>Who or what is being presented to (a person's node, an object's name); null while nothing is open.</summary>
        string PresentTo { get; }

        /// <summary>A topic can be presented right now.</summary>
        bool CanPresent { get; }

        /// <summary>Presents a journal topic. False (and nothing happens) if that isn't possible now.</summary>
        bool Present(string topicId);

        /// <summary>The topic was already presented to whoever or whatever is open now (marked "(shown)").</summary>
        bool IsPresented(string topicId);
    }
}
