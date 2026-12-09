using Unite.Indices.Search.Engine2.Criteria;

namespace Unite.Indices.Search.Engine2.IndexModel;

public class Document(string name, Type type)
{
    public string Name { get; } = name;
    public Type Type { get; } = type;
    public Type CriteriaType { get; } = typeof(DocumentCriteria<>).MakeGenericType(type);
}
