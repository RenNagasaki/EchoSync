using Echosync.Core.Presentation;

namespace Echosync.Core.Profiles;

public sealed record ConnectionProfile(ConnectionSettings Settings, bool ConnectAtStart);
