namespace Joey.Core;

public sealed record QueuedGraveyardCandidate(CardTarget Target, int SourceIndex, Card Card);
