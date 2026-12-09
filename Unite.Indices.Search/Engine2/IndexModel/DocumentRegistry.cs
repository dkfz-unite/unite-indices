using System.Reflection;
using Unite.Indices.Entities;

namespace Unite.Indices.Search.Engine2.IndexModel;

public class DocumentRegistry
{
    private static readonly Lazy<IReadOnlyList<Document>> _documents = new(BuildDocumentsList);

    public static IReadOnlyList<Document> All => _documents.Value;

    public static Document Find(string name)
    {
        return All.FirstOrDefault(document => string.Equals(document.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public static Document Find(Type type)
    {
        return All.FirstOrDefault(document => document.Type == type);
    }

    /// <exception cref="NotSupportedException">The type is not a searchable document.</exception>
    public static Document Get(Type type)
    {
        return Find(type) ?? throw new NotSupportedException($"{type.FullName} is not a searchable document.");
    }

    private static IReadOnlyList<Document> BuildDocumentsList()
    {
        //TODO: Search in all assemblies
        var documents = typeof(SearchableDocumentAttribute).Assembly.GetTypes()
            .Select(type => (Type: type, Attribute: type.GetCustomAttribute<SearchableDocumentAttribute>(false)))
            .Where(entry => entry.Attribute != null)
            .Select(entry => new Document(entry.Attribute.Name, entry.Type))
            .ToList();

        var duplicate = documents
            .GroupBy(document => document.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicate != null)
            throw new InvalidOperationException($"Searchable document name '{duplicate.Key}' is declared on {string.Join(", ", duplicate.Select(document => document.Type.FullName))}.");

        return documents;
    }
}
