using Blinds.Data;
using Blinds.Models;
using Microsoft.EntityFrameworkCore;

namespace Blinds.Scheduling;

/// <summary>Searches shifts for a slot that also leaves time for travel to the next customer.</summary>
public class InstallationScheduler(BlindsDbContext db, GoogleTravelTime travel, TimeProvider clock)
{


    public static bool Serves(decimal outboundMeters) => outboundMeters <= Constants.ServiceLimitMiles * 1609.344m;

    public static int MinutesFor(int blindCount) => checked(blindCount * Constants.InstallationMinutesPerBlind);

    public async Task<InstallationProposal?> FindAsync(InstallationInput input, int blindCount,
        CancellationToken cancellationToken, bool priceTravel = true)
    {
        // Read once so every shift, break and requested time uses the same local calendar.
        var settings = await db.InstallationSettings.AsNoTracking().SingleAsync(cancellationToken);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId);
        var date = input.Date!.Value;
        if (!TryLocalTime(zone, date, input.Start!.Value, out var start) ||
            !TryLocalTime(zone, date, input.End!.Value, out var end) || end <= start)
            throw new InstallationUnavailableException("Choose valid, unambiguous local times with the end after the start.");

        var now = clock.GetUtcNow();
        if (start <= now || start > now.AddDays(90))
            throw new InstallationUnavailableException("Choose a future installation window within the next 90 days.");


        if (string.IsNullOrWhiteSpace(settings.HeadquartersAddress))
            throw new InstallationUnavailableException("Installation scheduling is not configured yet.");

        // Reject distant homes before availability checks can mask the service-area message.
        // Always measure from HQ, even if billing is off or the employee starts elsewhere.
        var destination = input.Address!.Trim();
        var outbound = await travel.DistanceMetersAsync(settings.HeadquartersAddress, destination, cancellationToken);
        if (!Serves(outbound))
            throw new InstallationUnavailableException("Unfortunately, your area is not currently served by us.");

        var specialists = await db.InstallationSpecialists.AsNoTracking().AsSplitQuery()
            .Where(s => !input.SpecialistId.HasValue || s.Id == input.SpecialistId.Value)
            .Include(s => s.Shifts).Include(s => s.Breaks).Include(s => s.Vacations)
            .OrderBy(s => s.Id).ToListAsync(cancellationToken);
        TryLocalTime(zone, date, TimeOnly.MinValue, out var dayStart);
        TryLocalTime(zone, date.AddDays(1), TimeOnly.MinValue, out var dayEnd);
        var appointments = await db.Calendar(now).AsNoTracking()
            .Where(a => a.BusyFrom < dayEnd && a.End > dayStart)
            .OrderBy(a => a.Start).ToListAsync(cancellationToken);

        var duration = TimeSpan.FromMinutes(MinutesFor(blindCount));
        var buffer = TimeSpan.FromMinutes(settings.BreakMinutesBetweenCustomers);
        InstallationProposal? best = null;
        // Scope the cache to one search. A different departure time can change rush-hour travel.
        var estimates = new Dictionary<(string Origin, string Destination, DateTimeOffset Departure), TimeSpan>();

        async Task<TimeSpan> EstimateAsync(string origin, string target, DateTimeOffset departure)
        {
            var key = (origin, target, departure);
            if (estimates.TryGetValue(key, out var saved))
                return saved;

            if (estimates.Count >= 30)
                throw new InstallationUnavailableException("Try a shorter installation window or choose a specialist.");

            var estimate = await travel.EstimateAsync(origin, target, departure, cancellationToken);
            estimates.Add(key, estimate);
            return estimate;
        }

        async Task<(DateTimeOffset Departure, TimeSpan Drive)?> FindTripAsync(
            string origin, string target, DateTimeOffset departure, DateTimeOffset deadline,
            List<(DateTimeOffset Start, DateTimeOffset End)> breaks)
        {
            while (departure <= deadline)
            {
                var drive = await EstimateAsync(origin, target, departure);
                var arrival = departure + drive;
                if (arrival > deadline)
                    return null;

                var conflict = breaks.Where(block => block.Start < arrival && block.End > departure)
                    .OrderBy(block => block.Start).FirstOrDefault();
                if (conflict == default)
                    return (departure, drive);

                departure = conflict.End;
            }
            return null;
        }

        foreach (var specialist in specialists)
        {
            if (specialist.Vacations.Any(vacation => date >= vacation.FirstDay && date <= vacation.LastDay))
                continue;

            var blocks = new List<(DateTimeOffset Start, DateTimeOffset End)>();
            foreach (var block in specialist.Breaks.Where(b => b.Day is null || b.Day == date.DayOfWeek))
            {
                if (TryLocalTime(zone, date, block.Start, out var a) && TryLocalTime(zone, date, block.End, out var b))
                    blocks.Add((a, b));
            }

            var jobs = appointments.Where(a => a.InstallationSpecialistId == specialist.Id).ToArray();
            foreach (var shift in specialist.Shifts.Where(shift => shift.Day == date.DayOfWeek).OrderBy(shift => shift.Start))
            {
                if (!TryLocalTime(zone, date, shift.Start, out var shiftStart) ||
                    !TryLocalTime(zone, date, shift.End, out var shiftEnd))
                    continue;

                var candidate = start > shiftStart ? start : shiftStart;
                var deadline = end < shiftEnd ? end : shiftEnd;
                for (; candidate + duration <= deadline && (best is null || candidate < best.Start);
                    candidate = candidate.AddMinutes(1))
                {
                    var finish = candidate + duration;
                    if (jobs.Any(job => job.BusyFrom < finish && job.End > candidate) ||
                        blocks.Any(block => block.Start < finish && block.End > candidate))
                        continue;

                    var previous = jobs.LastOrDefault(job => job.End <= candidate);
                    var next = jobs.FirstOrDefault(job => job.Start >= finish);
                    var origin = previous?.Address ?? settings.HeadquartersAddress;
                    var departure = previous is null ? shiftStart : previous.End + buffer;
                    if (departure < shiftStart)
                        departure = shiftStart;
                    if (departure <= now)
                        departure = now.AddMinutes(1);
                    if (departure > candidate)
                        continue;

                    var incoming = await FindTripAsync(origin, destination, departure, candidate, blocks);
                    if (incoming is null || jobs.Any(job => job.BusyFrom < candidate && job.End > incoming.Value.Departure))
                        continue;

                    if (next is not null &&
                        await FindTripAsync(destination, next.Address, finish + buffer, next.Start, blocks) is null)
                        continue;

                    var labor = duration.TotalMinutes / 60;
                    var baseUsd = (decimal)labor * specialist.HourlyRateUsd;
                    var total = decimal.Round(baseUsd * (1 + settings.LaborMarkupPercent / 100) +
                        settings.LaborMarkupFlatUsd, 2, MidpointRounding.AwayFromZero);
                    best = new InstallationProposal(specialist.Id, specialist.Name, candidate, finish,
                        incoming.Value.Departure, (int)incoming.Value.Drive.TotalMinutes, total, settings.TimeZoneId);
                    break;
                }
            }
        }

        // Availability depends on adjacent jobs. Billing never does. Fetch the return leg
        // only once after finding a slot, and never reprice during the checkout recheck.
        if (best is null || !settings.TravelEnabled || !priceTravel) return best;
        var meters = checked(outbound + await travel.DistanceMetersAsync(destination, settings.HeadquartersAddress, cancellationToken));
        return best with { TravelMeters = meters, TravelTotalUsd = settings.TravelCharge(meters) };
    }

    private static bool TryLocalTime(TimeZoneInfo zone, DateOnly date, TimeOnly time, out DateTimeOffset result)
    {
        var local = date.ToDateTime(time);
        // Gaps have no UTC instant. Repeated hours have two. Require an unambiguous choice.
        if (zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local))
        {
            result = default;
            return false;
        }
        result = new DateTimeOffset(local, zone.GetUtcOffset(local));
        return true;
    }
}
