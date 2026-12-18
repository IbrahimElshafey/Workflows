namespace ResumableFunctions.Storage.EntityFrameworkCore;

public interface ICommandDelivery
{
    int Id { get; set; }
    int Status { get; set; }
    DateTime? ProcessedAt { get; set; }
    Guid? LeaseOwner { get; set; }
    DateTime? AvailableAt { get; set; }
    int Attempts { get; set; }
    string? LastError { get; set; }
}
