using System.Text.Json;
using RbxSwitcher.Core.Limiteds;
using Xunit;

namespace RbxSwitcher.Core.Tests;

/// <summary>
/// A trade sent and accepted on the site, where the app missed the live signal: it must still be found and confirmed
/// (02/12, a step with 3 Limiteds + a Souvenir Egg each way stayed "Em conferência"). Fictitious accounts and copies.
/// </summary>
public class TradeConfirmTests
{
    private static readonly DateTimeOffset Now = PlanFixture.Now;
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement;

    private static Dictionary<long, ItemMarket> Market => new(PlanFixture.Market)
    {
        [21] = new(21, "Snow Leopard Fedora", 1_613, null, null, 37.6, Now), [22] = new(22, "Shaggy", 1_553, null, null, 43.3, Now),
        [23] = new(23, "Green Ultimate Dragon Face", 1_481, null, null, 0, Now), [24] = new(24, "Souvenir Egg", 249, null, null, null, Now),
    };

    private static PlanStep Opened() => new()
    {
        Id = "E076", SourceId = PlanFixture.Alfa, SourceName = "FonteAlfa", DestinationId = PlanFixture.Kuba, DestinationName = "altconta72",
        Limiteds = [new(501, 21, "Snow Leopard Fedora", null, 1_141), new(502, 22, "Shaggy", null, 1_039), new(503, 23, "Green Ultimate Dragon Face", 27865, 1_037)],
        SourceSmall = new(504, 24, "Souvenir Egg", null), DestinationSmall = new(601, 24, "Souvenir Egg", null),
        State = StepState.Opened, CreatedUtc = Now.AddMinutes(-32), OpenedUtc = Now.AddMinutes(-2),
    };

    private static string V1(string src, string dst) => $$"""
        {"id":4242,"status":"Completed","created":"{{Now.AddMinutes(-1):O}}","isActive":false,"offers":[
          {"user":{"id":{{PlanFixture.Alfa}},"name":"a"},"userAssets":[{{src}}],"robux":0},
          {"user":{"id":{{PlanFixture.Kuba}},"name":"b"},"userAssets":[{{dst}}],"robux":0}]}
        """;
    private static string Num(int? n) => n?.ToString() ?? "null";
    private static string U(long uaid, long asset, string name, long rap, int? serial = null) =>
        $$"""{"id":{{uaid}},"assetId":{{asset}},"name":"{{name}}","serialNumber":{{Num(serial)}},"recentAveragePrice":{{rap}}}""";

    // The trade detail as Roblox gives it now (the shape the app's log recorded, 30/11): "tradeId", no date, items by
    // collectible instance with no copy id, the asset id as a string.
    private static string V2(string src, string dst, string status = "Completed") => $$"""
        {"tradeId":4242,"status":"{{status}}",
         "participantAOffer":{"user":{"id":{{PlanFixture.Alfa}},"name":"a","displayName":"a"},"items":[{{src}}],"robux":0},
         "participantBOffer":{"user":{"id":{{PlanFixture.Kuba}},"name":"b","displayName":"b"},"items":[{{dst}}],"robux":0} }
        """;
    private static string I(long asset, string name, int? serial = null, long rap = 1_000) =>
        $$"""{"collectibleItemInstanceId":"x-{{asset}}-{{Num(serial)}}","itemTarget":{"itemType":"Asset","targetId":"{{asset}}"},"itemName":"{{name}}","serialNumber":{{Num(serial)}},"originalPrice":null,"recentAveragePrice":{{rap}},"assetStock":0,"isOnHold":true}""";
    private static string CaseV2(string status = "Completed") => V2(
        string.Join(",", I(21, "Snow Leopard Fedora", rap: 1_613), I(23, "Green Ultimate Dragon Face", 27865, 1_481), I(22, "Shaggy", rap: 1_553), I(24, "Souvenir Egg", rap: 249)),
        I(24, "Souvenir Egg", rap: 249), status);

    [Fact]
    public void Regressao_an_opened_step_whose_trade_completed_is_not_reported_as_copies_leaving_without_it()
    {
        // After the trade: the source no longer lists the 3 Limiteds; the destination does not list them either —
        // Roblox's collectibles list leaves out copies on hold, and every copy just received is on hold.
        var s = PlanFixture.Settings((PlanFixture.Kuba, 10_000));
        var alfa = PlanFixture.Acc(PlanFixture.Alfa, "FonteAlfa", null, PlanFixture.Copy(505, 24, "Souvenir Egg", 249));
        var kuba = PlanFixture.Acc(PlanFixture.Kuba, "altconta72", "Alts");
        var step = Opened();
        var plan = new DistributionPlan { Steps = [step] };
        Planner.Revalidate(plan, new PlanInput([alfa, kuba], s, Market, Now));

        Assert.Equal(StepState.NeedsCheck, step.State);
        Assert.DoesNotContain("sem esta etapa", step.Attention);
        Assert.Contains("deve ter sido feita", step.Attention);
        Assert.True(PlanUpdates.NeedsLocating(step, Now)); // and the app looks for the trade by itself
    }

    [Fact]
    public void The_trade_of_the_case_matches_its_step_in_both_trade_formats()
    {
        var s = PlanFixture.Settings();
        // v1, with copy ids; the page picked another Souvenir Egg of the source (505 instead of 504).
        var v1 = TradeParsers.Detail(J(V1(
            string.Join(",", U(501, 21, "Snow Leopard Fedora", 1_613), U(503, 23, "Green Ultimate Dragon Face", 1_481, 27865), U(502, 22, "Shaggy", 1_553), U(505, 24, "Souvenir Egg", 249)),
            U(601, 24, "Souvenir Egg", 249))));
        Assert.Equal(VerifyOutcome.Matches, TradeVerifier.Verify(Opened(), v1, s, Market).Outcome);

        // v2, no copy ids: the same lot.
        var v2 = TradeParsers.Detail(J(CaseV2()));
        Assert.Equal(VerifyOutcome.Matches, TradeVerifier.Verify(Opened(), v2, s, Market).Outcome);

        var step = Opened();
        PlanUpdates.ApplyTrade(step, v2, TradeVerifier.Verify(step, v2, s, Market), [], Now);
        Assert.Equal((StepState.Completed, 4242L), (step.State, step.TradeId!.Value));
    }

    [Fact]
    public void Steps_opened_without_a_trade_are_looked_for_for_a_week()
    {
        Assert.True(PlanUpdates.NeedsLocating(Opened(), Now));
        var check = Opened(); check.State = StepState.NeedsCheck;
        Assert.True(PlanUpdates.NeedsLocating(check, Now));
        var linked = Opened(); linked.TradeId = 1;
        Assert.False(PlanUpdates.NeedsLocating(linked, Now));                    // its trade is read directly
        var suggestion = Opened(); suggestion.State = StepState.Suggested; suggestion.OpenedUtc = null;
        Assert.False(PlanUpdates.NeedsLocating(suggestion, Now));
        Assert.False(PlanUpdates.NeedsLocating(Opened(), Now.AddDays(8)));      // old: by hand ("Localizar trade")
    }

    [Fact]
    public void Looking_by_itself_the_app_takes_only_a_trade_that_matches()
    {
        var s = PlanFixture.Settings();
        var other = TradeParsers.Detail(J(V1(U(501, 21, "Snow Leopard Fedora", 1_613), U(601, 24, "Souvenir Egg", 249)))); // not the whole lot
        var right = TradeParsers.Detail(J(V1(
            string.Join(",", U(501, 21, "Snow Leopard Fedora", 1_613), U(502, 22, "Shaggy", 1_553), U(503, 23, "Green Ultimate Dragon Face", 1_481, 27865), U(504, 24, "Souvenir Egg", 249)),
            U(601, 24, "Souvenir Egg", 249))));
        Assert.Same(right, PlanUpdates.FirstMatching(Opened(), [other, right], s, Market));
        Assert.Null(PlanUpdates.FirstMatching(Opened(), [other], s, Market)); // a different trade is left for "Localizar trade"
    }

    [Fact]
    public void An_accept_is_a_signal_even_when_its_response_cannot_be_read()
    {
        var a = TradeSignals.From("POST", "https://trades.roblox.com/v1/trades/4242/accept", 200, null, "https://www.roblox.com/trades")!;
        Assert.Equal((TradeSignalKind.Accepted, 4242L), (a.Kind, a.TradeId!.Value));
        var s = TradeSignals.From("POST", "https://trades.roblox.com/v1/trades/send", 200, null, "https://www.roblox.com/users/11/trade")!;
        Assert.Equal((TradeSignalKind.Sent, (long?)null), (s.Kind, s.TradeId)); // the app then looks for the trade
    }

    [Fact]
    public void The_trade_trace_in_the_log_carries_no_values()
    {
        Assert.Equal("trades.roblox.com/v<n>/trades/<n>/accept", TradeSignals.Shape("https://trades.roblox.com/v1/trades/4242/accept?x=secret"));
        Assert.True(TradeSignals.LooksLikeTradeCall("POST", "https://apis.roblox.com/trades-api/v3/send"));
        Assert.False(TradeSignals.LooksLikeTradeCall("POST", "https://trades.roblox.com/v1/trades/send")); // already recognised
        Assert.False(TradeSignals.LooksLikeTradeCall("GET", "https://apis.roblox.com/trades-api/v3/x"));
        Assert.False(TradeSignals.LooksLikeTradeCall("POST", "https://example.com/trades/send"));
    }

    [Fact]
    public void A_trade_confirmed_days_later_keeps_its_date_and_brings_back_no_sold_copy()
    {
        // Made 2 days and 4 hours ago; found now. The destination already sold the Shaggy (its read no longer lists it).
        var s = PlanFixture.Settings();
        var created = Now.AddDays(-2).AddHours(-4);
        var trade = TradeParsers.Detail(J(V1(
            string.Join(",", U(501, 21, "Snow Leopard Fedora", 1_613), U(502, 22, "Shaggy", 1_553), U(503, 23, "Green Ultimate Dragon Face", 1_481, 27865), U(504, 24, "Souvenir Egg", 249)),
            U(601, 24, "Souvenir Egg", 249)).Replace(Now.AddMinutes(-1).ToString("O"), created.ToString("O"))));
        var alfa = PlanFixture.Acc(PlanFixture.Alfa, "FonteAlfa", null);
        var kuba = PlanFixture.Acc(PlanFixture.Kuba, "altconta72", "Alts", PlanFixture.Copy(501, 21, "Snow Leopard Fedora", 1_613), PlanFixture.Copy(503, 23, "Green Ultimate Dragon Face", 1_481));
        var step = Opened(); step.OpenedUtc = created.AddMinutes(-2); step.State = StepState.NeedsCheck;
        PlanUpdates.ApplyTrade(step, trade, TradeVerifier.Verify(step, trade, s, Market), [alfa, kuba], Now);

        Assert.Equal(StepState.Completed, step.State);
        Assert.Equal(created, step.CompletedUtc);                                    // not "now"
        Assert.DoesNotContain(kuba.Inventory!.Copies, c => c.UserAssetId == 502);   // the sold Shaggy does not come back
        Assert.DoesNotContain(PlanInventory.For(PlanFixture.Kuba, kuba.Inventory, null, [step], Now)!.Copies, c => c.UserAssetId == 502); // read after the hold
        Assert.Contains(step.History, h => h.Text.Contains("feita por volta de"));
    }

    [Fact]
    public void A_trade_seen_completing_now_still_moves_its_copies_on_hold()
    {
        var s = PlanFixture.Settings();
        var trade = TradeParsers.Detail(J(V1(
            string.Join(",", U(501, 21, "Snow Leopard Fedora", 1_613), U(502, 22, "Shaggy", 1_553), U(503, 23, "Green Ultimate Dragon Face", 1_481, 27865), U(504, 24, "Souvenir Egg", 249)),
            U(601, 24, "Souvenir Egg", 249))));
        var kuba = PlanFixture.Acc(PlanFixture.Kuba, "altconta72", "Alts");
        var step = Opened();
        PlanUpdates.ApplyTrade(step, trade, TradeVerifier.Verify(step, trade, s, Market), [PlanFixture.Acc(PlanFixture.Alfa, "FonteAlfa", null), kuba], Now);
        Assert.Equal(Now, step.CompletedUtc);
        Assert.Contains(kuba.Inventory!.Copies, c => c.UserAssetId == 502 && c.OnHold == true);
    }

    [Fact]
    public void Regressao_the_trade_detail_Roblox_gives_now_is_read()
    {
        // Before: "trade: id ausente" for every trade (the detail names it "tradeId"), so no trade could be confirmed —
        // "Achei trades com essa conta, mas nenhuma pôde ser lida ou conferida".
        var t = TradeParsers.Detail(J(CaseV2()));
        Assert.Equal(4242, t.Id);
        Assert.True(t.IsCompleted);
        Assert.Null(t.CreatedUtc);
        var src = t.Offers.Single(o => o.UserId == PlanFixture.Alfa);
        Assert.Equal([21L, 23L, 22L, 24L], src.Items.Select(i => i.AssetId));       // the asset id comes as a string
        Assert.All(src.Items, i => Assert.Null(i.UserAssetId));
        Assert.Equal(27865, src.Items[1].Serial);
        Assert.Equal("x-21-null", src.Items[0].InstanceId);
        Assert.Single(t.Offers.Single(o => o.UserId == PlanFixture.Kuba).Items);
    }

    [Fact]
    public void Trade_statuses_are_read_whatever_their_casing()
    {
        Assert.Equal("Completed", TradeParsers.Status("COMPLETED"));
        Assert.Equal("Declined", TradeParsers.Status("TRADE_STATUS_DECLINED"));
        Assert.Equal("RejectedDueToError", TradeParsers.Status("rejected_due_to_error"));
        Assert.Equal("Open", TradeParsers.Status("Open"));
        Assert.Equal("Algo", TradeParsers.Status("Algo"));
        Assert.True(TradeParsers.Detail(J(CaseV2("COMPLETED"))).IsCompleted);
        Assert.True(TradeParsers.Detail(J(CaseV2("TRADE_STATUS_EXPIRED"))).IsClosedWithoutTrade);
        Assert.Equal(StepState.Sent, Applied(TradeParsers.Detail(J(CaseV2("Open")))).State);
    }

    [Fact]
    public void A_trade_without_a_date_found_days_later_takes_the_date_of_its_row_in_the_list()
    {
        var s = PlanFixture.Settings();
        var created = Now.AddDays(-2).AddHours(-4);
        var detail = TradeParsers.Detail(J(CaseV2()));
        var listed = TradeParsers.WithListDate(detail, created);
        Assert.Equal(created, listed.CreatedUtc);
        Assert.Equal(listed, TradeParsers.WithListDate(listed, Now));                // a date already known stays

        var alfa = PlanFixture.Acc(PlanFixture.Alfa, "FonteAlfa", null);
        var kuba = PlanFixture.Acc(PlanFixture.Kuba, "altconta72", "Alts", PlanFixture.Copy(501, 21, "Snow Leopard Fedora", 1_613), PlanFixture.Copy(503, 23, "Green Ultimate Dragon Face", 1_481));
        var step = Opened(); step.OpenedUtc = created.AddMinutes(-2); step.State = StepState.NeedsCheck;
        var v = TradeVerifier.Verify(step, listed, s, Market);
        Assert.Equal(VerifyOutcome.Matches, v.Outcome);
        PlanUpdates.ApplyTrade(step, listed, v, [alfa, kuba], Now);
        Assert.Equal((StepState.Completed, created), (step.State, step.CompletedUtc));
        Assert.DoesNotContain(kuba.Inventory!.Copies, c => c.UserAssetId == 502);   // the sold Shaggy does not come back
    }

    [Fact]
    public void A_trade_received_shows_its_copies_on_hold_from_the_date_of_the_list()
    {
        var created = Now.AddHours(-5);
        var arrivals = HoldClock.FromTrade(TradeParsers.Detail(J(CaseV2())), PlanFixture.Kuba, null, created).ToList();
        Assert.Equal(4, arrivals.Count);
        Assert.All(arrivals, a => Assert.Equal(created, a.AtUtc));
    }

    private static PlanStep Applied(TradeDetail t)
    {
        var step = Opened();
        PlanUpdates.ApplyTrade(step, t, TradeVerifier.Verify(step, t, PlanFixture.Settings(), Market), [], Now);
        return step;
    }

    [Fact]
    public void Regressao_a_dynamic_head_listed_under_its_bundle_id_is_the_planned_copy()
    {
        // 02/12, E076: the trade lists the Green Ultimate Dragon Face as itemType "Bundle" with the bundle's id; before,
        // "não está na trade" + "item não planejado saiu: Green Ultimate Dragon Face #27865".
        string Bundle(long id, string name, int serial) =>
            $$"""{"collectibleItemInstanceId":"x-b{{id}}","itemTarget":{"itemType":"Bundle","targetId":"{{id}}"},"itemName":"{{name}}","serialNumber":{{serial}},"originalPrice":null,"recentAveragePrice":1481,"assetStock":0,"isOnHold":false}""";
        var t = TradeParsers.Detail(J(V2(
            string.Join(",", I(21, "Snow Leopard Fedora", rap: 1_613), I(22, "Shaggy", rap: 1_553), Bundle(9_023, "Green Ultimate Dragon Face", 27865), I(24, "Souvenir Egg", rap: 249)),
            I(24, "Souvenir Egg", rap: 249))));
        var step = Opened();
        var v = TradeVerifier.Verify(step, t, PlanFixture.Settings(), Market);
        Assert.Equal(VerifyOutcome.Matches, v.Outcome);
        Assert.Contains(v.Limiteds!, c => c.UserAssetId == 503 && c.AssetId == 23); // the inventory's copy, not the bundle id

        // Another bundle with the same name but another serial is not that copy.
        var wrong = TradeParsers.Detail(J(V2(
            string.Join(",", I(21, "Snow Leopard Fedora", rap: 1_613), I(22, "Shaggy", rap: 1_553), Bundle(9_023, "Green Ultimate Dragon Face", 111), I(24, "Souvenir Egg", rap: 249)),
            I(24, "Souvenir Egg", rap: 249))));
        Assert.Equal(VerifyOutcome.NeedsCheck, TradeVerifier.Verify(Opened(), wrong, PlanFixture.Settings(), Market).Outcome);
    }
}
