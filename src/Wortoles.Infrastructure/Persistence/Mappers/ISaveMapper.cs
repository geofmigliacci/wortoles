using Wortoles.Domain;
using Wortoles.Format.Edits;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>One part of a save: reads it into the campaign, and writes back whatever differs.</summary>
internal interface ISaveMapper
{
    void Read(SaveContext save, Campaign campaign);

    /// <summary>
    /// Adds to <paramref name="plan"/> the edits that make the save hold what the campaign holds, and nothing when it already does:
    /// that is also how a written save is checked.
    /// </summary>
    ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan);
}