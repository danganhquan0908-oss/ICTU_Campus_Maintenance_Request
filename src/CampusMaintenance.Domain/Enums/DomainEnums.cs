namespace CampusMaintenance.Domain.Enums;

public enum UserRole
{
    Student = 1,
    Coordinator = 2,
    Technician = 3,
    SuperAdmin = 4
}

public enum UserStatus
{
    Active = 1,
    Inactive = 2
}

/// <summary>
/// 7-state lifecycle for routine campus maintenance requests (PRD v2.0 / CR-02).
/// </summary>
public enum RequestStatus
{
    Received = 1,
    NeedsInformation = 2,
    Assigned = 3,
    InProgress = 4,
    Resolved = 5,
    Closed = 6,
    Cancelled = 7
}

/// <summary>
/// 3 routine priority tiers aligned with Team 5 / Georgetown E02 reference.
/// Emergency response is strictly out of scope.
/// </summary>
public enum PriorityLevel
{
    Urgent = 1,
    Routine = 2,
    Scheduled = 3
}

public enum RoomType
{
    Classroom = 1,
    Laboratory = 2,
    LectureHall = 3,
    CommonArea = 4,
    Other = 5
}

public enum AttachmentStage
{
    Reported = 1,
    Clarification = 2,
    AfterRepair = 3
}
