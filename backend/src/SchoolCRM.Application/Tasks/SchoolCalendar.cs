namespace SchoolCRM.Application.Tasks;

// Calendar deadlines use the school's configured zone, independent of the container and browser.
public sealed class SchoolCalendar(TimeProvider timeProvider, TimeZoneInfo timeZone)
{
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), timeZone).DateTime);
    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;
}
