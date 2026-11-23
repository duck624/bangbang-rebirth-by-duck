using BangBang.Domain;

namespace BangBang.Application;

public interface ISourceMaps
{
    IReadOnlyList<int> Ids { get; }
    SourceMapDefinition Get(int id);
}
