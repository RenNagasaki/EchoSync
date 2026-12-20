using System.Text;
using Echosync.Data.Protocol;

namespace Echosync.Server.Tests.Protocol;

public class ProtocolCodecTests
{
    private readonly ProtocolCodec codec = new();

    private T RoundTrip<T>(T message) where T : ProtocolMessage
    {
        var json = codec.Encode(message);
        Assert.True(codec.TryDecode(json, out var decoded, out _), json);
        return Assert.IsType<T>(decoded);
    }

    private void AssertBadMessage(string json)
    {
        Assert.False(codec.TryDecode(json, out var message, out var errorCode));
        Assert.Null(message);
        Assert.Equal(ErrorCode.BadMessage, errorCode);
    }

    [Fact]
    public void Hello_EncodesExactJson_AndRoundTrips()
    {
        var message = new HelloMessage(2, "1.0.0.0");

        Assert.Equal("""{"type":"hello","protocol":2,"clientVersion":"1.0.0.0"}""", codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Equal(2, decoded.Protocol);
        Assert.Equal("1.0.0.0", decoded.ClientVersion);
    }

    [Fact]
    public void Welcome_RoundTrips()
    {
        var decoded = RoundTrip(new WelcomeMessage(2, "2.0.0"));

        Assert.Equal(2, decoded.Protocol);
        Assert.Equal("2.0.0", decoded.ServerVersion);
    }

    [Fact]
    public void Join_WithSettingsAndResumeToken_EncodesExactJson_AndRoundTrips()
    {
        var message = new JoinMessage("my-group_1", "secret", "Alice", new ChannelSettings(CutsceneSkipMode.Synced), "tok123");

        Assert.Equal(
            """{"type":"join","channel":"my-group_1","password":"secret","displayName":"Alice","settings":{"cutsceneSkip":"synced"},"resumeToken":"tok123"}""",
            codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Equal("my-group_1", decoded.Channel);
        Assert.Equal("secret", decoded.Password);
        Assert.Equal("Alice", decoded.DisplayName);
        Assert.Equal(CutsceneSkipMode.Synced, decoded.Settings!.CutsceneSkip);
        Assert.Equal("tok123", decoded.ResumeToken);
    }

    [Fact]
    public void Join_WithoutOptionalFields_OmitsThem_AndDecodesThemAsNull()
    {
        var message = new JoinMessage("room", "pw", "");

        Assert.Equal("""{"type":"join","channel":"room","password":"pw","displayName":""}""", codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Null(decoded.Settings);
        Assert.Null(decoded.ResumeToken);
        Assert.Equal("", decoded.DisplayName);
    }

    [Fact]
    public void Joined_RoundTrips()
    {
        var decoded = RoundTrip(new JoinedMessage("room", "m-42", "tok-9", true, new ChannelSettings(CutsceneSkipMode.Free)));

        Assert.Equal("room", decoded.Channel);
        Assert.Equal("m-42", decoded.MemberId);
        Assert.Equal("tok-9", decoded.ResumeToken);
        Assert.True(decoded.Resumed);
        Assert.Equal(CutsceneSkipMode.Free, decoded.Settings.CutsceneSkip);
    }

    [Theory]
    [InlineData("leave")]
    [InlineData("dialogueExit")]
    [InlineData("ping")]
    [InlineData("pong")]
    public void FieldlessMessages_EncodeAsTypeOnly_AndDecodeToTheirRecord(string type)
    {
        ProtocolMessage message = type switch
        {
            "leave" => new LeaveMessage(),
            "dialogueExit" => new DialogueExitMessage(),
            "ping" => new PingMessage(),
            _ => new PongMessage(),
        };

        var json = codec.Encode(message);

        Assert.Equal($$"""{"type":"{{type}}"}""", json);
        Assert.True(codec.TryDecode(json, out var decoded, out _));
        Assert.Equal(message.GetType(), decoded.GetType());
    }

    [Fact]
    public void Location_EncodesExactJson_AndRoundTrips()
    {
        var message = new LocationMessage(40, 132, 1, 12.5f, -3.25f, 100f);

        Assert.Equal(
            """{"type":"location","worldId":40,"territoryId":132,"instanceId":1,"x":12.5,"y":-3.25,"z":100}""",
            codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Equal(40u, decoded.WorldId);
        Assert.Equal(132u, decoded.TerritoryId);
        Assert.Equal(1u, decoded.InstanceId);
        Assert.Equal(12.5f, decoded.X);
        Assert.Equal(-3.25f, decoded.Y);
        Assert.Equal(100f, decoded.Z);
    }

    [Fact]
    public void DialogueEnter_RoundTrips()
    {
        var decoded = RoundTrip(new DialogueEnterMessage("npc:1003", "event:66045", "de"));

        Assert.Equal("npc:1003", decoded.NpcKey);
        Assert.Equal("event:66045", decoded.EventKey);
        Assert.Equal("de", decoded.Language);
    }

    [Fact]
    public void Line_EncodesKindAsLowercaseName_AndRoundTrips()
    {
        var message = new LineMessage(3, LineKind.Choice, "ab12cd");

        Assert.Equal("""{"type":"line","lineIndex":3,"kind":"choice","textHash":"ab12cd"}""", codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Equal(3, decoded.LineIndex);
        Assert.Equal(LineKind.Choice, decoded.Kind);
        Assert.Equal("ab12cd", decoded.TextHash);
    }

    [Fact]
    public void Line_KindSkip_IsBadMessage()
    {
        AssertBadMessage("""{"type":"line","lineIndex":7,"kind":"skip","textHash":""}""");
    }

    [Fact]
    public void SkipPrompt_EncodesExactJson_AndRoundTrips()
    {
        var message = new SkipPromptMessage(true);

        Assert.Equal("""{"type":"skipPrompt","open":true}""", codec.Encode(message));
        Assert.True(RoundTrip(message).Open);
        Assert.False(RoundTrip(new SkipPromptMessage(false)).Open);
    }

    [Fact]
    public void SkipPrompt_WithoutOpen_IsBadMessage()
    {
        AssertBadMessage("""{"type":"skipPrompt"}""");
    }

    [Fact]
    public void Cutscene_EncodesExactJson_AndRoundTrips()
    {
        var message = new CutsceneMessage(true);

        Assert.Equal("""{"type":"cutscene","active":true}""", codec.Encode(message));
        Assert.True(RoundTrip(message).Active);
    }

    [Fact]
    public void Cutscene_WithoutActive_IsBadMessage()
    {
        AssertBadMessage("""{"type":"cutscene","cutsceneKey":"MANWIL005"}""");
    }

    [Fact]
    public void Cutscene_WithUnknownKeyField_IgnoresIt()
    {
        Assert.True(codec.TryDecode("""{"type":"cutscene","active":false,"cutsceneKey":"MANWIL005"}""", out var decoded, out _));
        Assert.False(Assert.IsType<CutsceneMessage>(decoded).Active);
    }

    [Fact]
    public void Error_NotReadyWithKind_EncodesExactJson_AndRoundTrips()
    {
        var message = new ErrorMessage(ErrorCode.NotReady, "stale", LineKind.Skip);

        Assert.Equal("""{"type":"error","code":"notReady","message":"stale","kind":"skip"}""", codec.Encode(message));
        Assert.Equal(LineKind.Skip, RoundTrip(message).Kind);
        Assert.Null(RoundTrip(new ErrorMessage(ErrorCode.NotReady, "stale")).Kind);
    }

    [Fact]
    public void Ready_RoundTrips()
    {
        var decoded = RoundTrip(new ReadyMessage(5, LineKind.Line));

        Assert.Equal(5, decoded.LineIndex);
        Assert.Equal(LineKind.Line, decoded.Kind);
    }

    [Fact]
    public void ContinueWithoutWaiting_EncodesExactJson_AndRoundTrips()
    {
        var message = new ContinueWithoutWaitingMessage(2, LineKind.Skip);

        Assert.Equal("""{"type":"continueWithoutWaiting","lineIndex":2,"kind":"skip"}""", codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Equal(2, decoded.LineIndex);
        Assert.Equal(LineKind.Skip, decoded.Kind);
    }

    [Fact]
    public void Members_EncodesExactJson_AndRoundTrips()
    {
        var message = new MembersMessage([new MemberInfo("m1", "Alice", true), new MemberInfo("m2", "", false)]);

        Assert.Equal(
            """{"type":"members","members":[{"memberId":"m1","displayName":"Alice","connected":true},{"memberId":"m2","displayName":"","connected":false}]}""",
            codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Equal(2, decoded.Members.Count);
        Assert.Equal(new MemberInfo("m1", "Alice", true), decoded.Members[0]);
        Assert.Equal(new MemberInfo("m2", "", false), decoded.Members[1]);
    }

    [Fact]
    public void GroupState_WithHold_EncodesExactJson_AndRoundTrips()
    {
        var message = new GroupStateMessage(
            0,
            LineKind.Line,
            [new GroupMemberInfo("m1", "Alice", true, true), new GroupMemberInfo("m2", "Bob", false, false)],
            1,
            1765620000000);

        Assert.Equal(
            """{"type":"groupState","lineIndex":0,"kind":"line","members":[{"memberId":"m1","displayName":"Alice","ready":true,"connected":true},{"memberId":"m2","displayName":"Bob","ready":false,"connected":false}],"nearbyCount":1,"holdUntil":1765620000000}""",
            codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Equal(0, decoded.LineIndex);
        Assert.Equal(LineKind.Line, decoded.Kind);
        Assert.Equal(new GroupMemberInfo("m1", "Alice", true, true), decoded.Members[0]);
        Assert.Equal(new GroupMemberInfo("m2", "Bob", false, false), decoded.Members[1]);
        Assert.Equal(1, decoded.NearbyCount);
        Assert.Equal(1765620000000L, decoded.HoldUntil);
    }

    [Fact]
    public void GroupState_WithoutHold_OmitsHoldUntil()
    {
        var message = new GroupStateMessage(4, LineKind.Choice, [new GroupMemberInfo("m1", "A", false, true)], 0);

        Assert.Equal(
            """{"type":"groupState","lineIndex":4,"kind":"choice","members":[{"memberId":"m1","displayName":"A","ready":false,"connected":true}],"nearbyCount":0}""",
            codec.Encode(message));
        Assert.Null(RoundTrip(message).HoldUntil);
    }

    [Fact]
    public void GroupState_WithOthers_EncodesExactJson_AndRoundTrips()
    {
        var message = new GroupStateMessage(
            3,
            LineKind.Line,
            [new GroupMemberInfo("m1", "Alice", true, true)],
            0,
            Others: [new OtherParticipantInfo("m3", "Carol", true, false, 1), new OtherParticipantInfo("m4", "Dave", false, true)]);

        Assert.Equal(
            """{"type":"groupState","lineIndex":3,"kind":"line","members":[{"memberId":"m1","displayName":"Alice","ready":true,"connected":true}],"nearbyCount":0,"others":[{"memberId":"m3","displayName":"Carol","connected":true,"released":false,"lineIndex":1},{"memberId":"m4","displayName":"Dave","connected":false,"released":true}]}""",
            codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Equal(
            [new OtherParticipantInfo("m3", "Carol", true, false, 1), new OtherParticipantInfo("m4", "Dave", false, true, null)],
            decoded.Others);
    }

    [Fact]
    public void GroupState_WithEmptyOthers_EncodesAnEmptyArray_AndRoundTrips()
    {
        var message = new GroupStateMessage(0, LineKind.Skip, [new GroupMemberInfo("m1", "A", false, true)], 0, Others: []);

        Assert.Equal(
            """{"type":"groupState","lineIndex":0,"kind":"skip","members":[{"memberId":"m1","displayName":"A","ready":false,"connected":true}],"nearbyCount":0,"others":[]}""",
            codec.Encode(message));
        Assert.Equal(new List<OtherParticipantInfo>(), RoundTrip(message).Others);
    }

    [Fact]
    public void GroupState_WithoutOthers_OmitsTheField_AndDecodesItAsNull()
    {
        const string json = """{"type":"groupState","lineIndex":4,"kind":"choice","members":[],"nearbyCount":2}""";

        Assert.True(codec.TryDecode(json, out var decoded, out _));
        var message = Assert.IsType<GroupStateMessage>(decoded);
        Assert.Null(message.Others);
        Assert.Equal(2, message.NearbyCount);
        Assert.DoesNotContain("others", codec.Encode(new GroupStateMessage(4, LineKind.Choice, [], 2)), StringComparison.Ordinal);
    }

    [Fact]
    public void Release_RoundTrips()
    {
        var decoded = RoundTrip(new ReleaseMessage(9, LineKind.Choice));

        Assert.Equal(9, decoded.LineIndex);
        Assert.Equal(LineKind.Choice, decoded.Kind);
    }

    [Theory]
    [InlineData(ErrorCode.ProtocolMismatch, "protocolMismatch")]
    [InlineData(ErrorCode.AuthFailed, "authFailed")]
    [InlineData(ErrorCode.InvalidChannel, "invalidChannel")]
    [InlineData(ErrorCode.RateLimited, "rateLimited")]
    [InlineData(ErrorCode.NotReady, "notReady")]
    [InlineData(ErrorCode.NotJoined, "notJoined")]
    [InlineData(ErrorCode.BadMessage, "badMessage")]
    public void Error_EncodesCodeAsDocumentedName_AndRoundTrips(ErrorCode code, string wireName)
    {
        var message = new ErrorMessage(code, "details");

        Assert.Equal($$"""{"type":"error","code":"{{wireName}}","message":"details"}""", codec.Encode(message));
        var decoded = RoundTrip(message);
        Assert.Equal(code, decoded.Code);
        Assert.Equal("details", decoded.Message);
    }

    [Fact]
    public void Decode_AcceptsTypeAfterOtherFields()
    {
        Assert.True(codec.TryDecode("""{"protocol":2,"clientVersion":"x","type":"hello"}""", out var decoded, out _));

        Assert.Equal(new HelloMessage(2, "x"), decoded);
    }

    [Fact]
    public void Decode_IgnoresUnknownFields()
    {
        Assert.True(codec.TryDecode("""{"type":"ready","lineIndex":1,"kind":"line","extra":true}""", out var decoded, out _));

        Assert.Equal(new ReadyMessage(1, LineKind.Line), decoded);
    }

    [Fact]
    public void Decode_Utf8Bytes_DecodesSameAsString()
    {
        var bytes = Encoding.UTF8.GetBytes("""{"type":"release","lineIndex":2,"kind":"line"}""");

        Assert.True(codec.TryDecode(bytes, out var decoded, out _));
        Assert.Equal(new ReleaseMessage(2, LineKind.Line), decoded);
    }

    [Theory]
    [InlineData("""{"type":"teleport","x":1}""")]
    [InlineData("""{"type":"Hello","protocol":2,"clientVersion":"x"}""")]
    [InlineData("""{"protocol":2,"clientVersion":"x"}""")]
    [InlineData("""{"type":7}""")]
    public void Decode_UnknownOrMissingType_IsBadMessage(string json) => AssertBadMessage(json);

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{"type":"ping" """)]
    [InlineData("""["ping"]""")]
    [InlineData("null")]
    public void Decode_InvalidJson_IsBadMessage(string json) => AssertBadMessage(json);

    [Theory]
    [InlineData("""{"type":"hello","protocol":2}""")]
    [InlineData("""{"type":"join","channel":"room","password":"pw"}""")]
    [InlineData("""{"type":"join","channel":null,"password":"pw","displayName":""}""")]
    [InlineData("""{"type":"location","worldId":1,"territoryId":2,"instanceId":0,"x":1,"y":2}""")]
    [InlineData("""{"type":"line","lineIndex":1,"kind":"line"}""")]
    [InlineData("""{"type":"ready","kind":"line"}""")]
    [InlineData("""{"type":"error","code":"badMessage"}""")]
    [InlineData("""{"type":"joined","channel":"r","memberId":"m","resumeToken":"t","resumed":false}""")]
    [InlineData("""{"type":"join","channel":"r","password":"p","displayName":"","settings":{}}""")]
    public void Decode_MissingRequiredField_IsBadMessage(string json) => AssertBadMessage(json);

    [Theory]
    [InlineData("""{"type":"ready","lineIndex":1,"kind":"talk"}""")]
    [InlineData("""{"type":"ready","lineIndex":1,"kind":0}""")]
    [InlineData("""{"type":"location","worldId":-1,"territoryId":2,"instanceId":0,"x":1,"y":2,"z":3}""")]
    [InlineData("""{"type":"hello","protocol":"2","clientVersion":"x"}""")]
    [InlineData("""{"type":"join","channel":"r","password":"p","displayName":"","settings":{"cutsceneSkip":"sometimes"}}""")]
    public void Decode_WrongFieldValueType_IsBadMessage(string json) => AssertBadMessage(json);

    [Fact]
    public void Decode_MessageOfExactly4KiB_IsAccepted()
    {
        var json = PaddedHello(ProtocolLimits.MaxMessageBytes);
        Assert.Equal(4096, Encoding.UTF8.GetByteCount(json));

        Assert.True(codec.TryDecode(json, out var decoded, out _));
        Assert.Equal(2, Assert.IsType<HelloMessage>(decoded).Protocol);
    }

    [Fact]
    public void Decode_MessageOver4KiB_IsBadMessage()
    {
        var json = PaddedHello(ProtocolLimits.MaxMessageBytes + 1);

        AssertBadMessage(json);
        Assert.False(codec.TryDecode(Encoding.UTF8.GetBytes(json), out _, out var errorCode));
        Assert.Equal(ErrorCode.BadMessage, errorCode);
    }

    [Fact]
    public void Decode_SizeIsMeasuredInUtf8Bytes()
    {
        // 2100 chars of a 2-byte character: under 4096 chars, over 4096 bytes.
        var json = $$"""{"type":"hello","protocol":2,"clientVersion":"{{new string('\u00e9', 2100)}}"}""";
        Assert.True(json.Length < ProtocolLimits.MaxMessageBytes);

        AssertBadMessage(json);
    }

    [Fact]
    public void Decode_KeyOf64Characters_IsAccepted()
    {
        var key = new string('k', 64);

        Assert.True(codec.TryDecode($$"""{"type":"dialogueEnter","npcKey":"{{key}}","eventKey":"e","language":"en"}""", out var decoded, out _));
        Assert.Equal(key, Assert.IsType<DialogueEnterMessage>(decoded).NpcKey);
    }

    [Theory]
    [InlineData("npcKey")]
    [InlineData("eventKey")]
    [InlineData("language")]
    public void Decode_DialogueEnterKeyOver64Characters_IsBadMessage(string field)
    {
        var values = new Dictionary<string, string> { ["npcKey"] = "n", ["eventKey"] = "e", ["language"] = "en" };
        values[field] = new string('k', 65);

        AssertBadMessage($$"""{"type":"dialogueEnter","npcKey":"{{values["npcKey"]}}","eventKey":"{{values["eventKey"]}}","language":"{{values["language"]}}"}""");
    }

    [Fact]
    public void Decode_TextHashOver64Characters_IsBadMessage()
    {
        AssertBadMessage($$"""{"type":"line","lineIndex":0,"kind":"line","textHash":"{{new string('a', 65)}}"}""");
    }

    [Fact]
    public void Line_WithLineKey_EncodesExactJson_AndRoundTrips()
    {
        var message = new LineMessage(9, LineKind.Line, "ab12cd", "0F1E2D3C4B5A6978");

        Assert.Equal("""{"type":"line","lineIndex":9,"kind":"line","textHash":"ab12cd","lineKey":"0F1E2D3C4B5A6978"}""", codec.Encode(message));
        Assert.Equal("0F1E2D3C4B5A6978", RoundTrip(message).LineKey);
    }

    [Fact]
    public void Line_WithoutLineKey_DecodesToNull()
    {
        Assert.True(codec.TryDecode("""{"type":"line","lineIndex":1,"kind":"line","textHash":"h"}""", out var decoded, out _));
        Assert.Null(Assert.IsType<LineMessage>(decoded).LineKey);
    }

    [Fact]
    public void Decode_EmptyLineKey_IsBadMessage()
    {
        AssertBadMessage("""{"type":"line","lineIndex":0,"kind":"line","textHash":"h","lineKey":""}""");
    }

    [Theory]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void Decode_LineKeyLength_AllowsAtMost64Characters(int length, bool expected)
    {
        var json = $$"""{"type":"line","lineIndex":0,"kind":"line","textHash":"h","lineKey":"{{new string('k', length)}}"}""";

        Assert.Equal(expected, codec.TryDecode(json, out _, out _));
    }

    [Fact]
    public void Decode_FiveKibGroupState_FailsWithClientLimit_AndSucceedsWithServerLimit()
    {
        var members = Enumerable.Range(0, 60)
            .Select(i => new GroupMemberInfo($"member-{i:D3}", $"Display name {i:D3}", i % 2 == 0, true))
            .ToList();
        var bytes = Encoding.UTF8.GetBytes(codec.Encode(new GroupStateMessage(2, LineKind.Line, members, 0)));
        Assert.InRange(bytes.Length, 5 * 1024, ProtocolLimits.MaxServerMessageBytes);

        Assert.False(codec.TryDecode(bytes, out _, out var errorCode));
        Assert.Equal(ErrorCode.BadMessage, errorCode);
        Assert.True(codec.TryDecode(bytes, ProtocolLimits.MaxServerMessageBytes, out var decoded, out _));
        Assert.Equal(60, Assert.IsType<GroupStateMessage>(decoded).Members.Count);
    }

    private static string PaddedHello(int totalBytes)
    {
        const string head = "{\"type\":\"hello\",\"protocol\":2,\"clientVersion\":\"";
        const string tail = "\"}";
        return head + new string('v', totalBytes - head.Length - tail.Length) + tail;
    }
}
