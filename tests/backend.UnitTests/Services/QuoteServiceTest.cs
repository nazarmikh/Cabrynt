using Microsoft.Extensions.Options;
using Project.DTOs;
using Project.Enums;
using Project.Services;

namespace backend.UnitTests.Services;

public class QuoteServiceTest
{
    [Fact]
    public async Task CalculateAsync_UsesPortoLocalTimeForNightSurcharge()
    {
        var service = new QuoteService(
            new PriceService(),
            new StubRouteEstimator(),
            new StubTripDurationEstimator(),
            Options.Create(new TripDurationModelOptions { ExpectedVersion = "1.0.0" }));

        var request = new RideRequestDto
        {
            DepartureLatitude = 41.149,
            DepartureLongitude = -8.611,
            DestinationLatitude = 41.16,
            DestinationLongitude = -8.64,
            PreferredServiceTier = VehicleType.Standard
        };

        // 21:30 UTC in July is 22:30 WEST in Porto -> night surcharge applies.
        var summerNight = await service.CalculateAsync(
            request,
            new DateTimeOffset(2026, 7, 15, 21, 30, 0, TimeSpan.Zero));
        Assert.True(summerNight.Breakdown.IsNightRateApplied);

        // 05:30 UTC in July is 06:30 WEST in Porto -> night surcharge does not apply.
        var summerMorning = await service.CalculateAsync(
            request,
            new DateTimeOffset(2026, 7, 15, 5, 30, 0, TimeSpan.Zero));
        Assert.False(summerMorning.Breakdown.IsNightRateApplied);
    }

    private sealed class StubRouteEstimator : IRouteEstimator
    {
        public Task<RouteEstimate> EstimateAsync(RouteRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new RouteEstimate(5d, 10d, RouteEstimateSource.Osrm));
    }

    private sealed class StubTripDurationEstimator : ITripDurationEstimator
    {
        public Task<TripDurationEstimate> EstimateAsync(
            RouteRequest route,
            RouteEstimate routeEstimate,
            DateTimeOffset quoteRequestedAt,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new TripDurationEstimate(routeEstimate.DurationMinutes, TripDurationEstimateSource.Osrm));
    }
}
