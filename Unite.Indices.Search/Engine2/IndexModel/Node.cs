using System.Reflection;

namespace Unite.Indices.Search.Engine2.IndexModel;

public sealed class Node(Document document, PropertyInfo key, int level, Document root, Document parent)
{
    public Document Document { get; } = document;
    public PropertyInfo Key { get; } = key;
    public int Level { get; } = level;
    public Document Root { get; } = root;

    /// <summary>
    /// Document type of the parent entity, null for a root.
    /// </summary>
    public Document Parent { get; } = parent;
}
