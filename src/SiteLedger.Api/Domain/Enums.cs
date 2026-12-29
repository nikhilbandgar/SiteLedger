namespace SiteLedger.Api.Domain;

public enum UserRole
{
    Owner = 1,
    ProjectManager = 2,
    SiteEngineer = 3,
    Accountant = 4,
    Storekeeper = 5,
    ClientViewer = 6
}

public enum SiteStatus
{
    Planning = 0,
    Active = 1,
    OnHold = 2,
    Completed = 3
}

public enum DocumentCategory
{
    Drawing = 1,
    WorkOrder = 2,
    Challan = 3,
    Invoice = 4,
    Permit = 5,
    SitePhoto = 6,
    Other = 99
}

public enum DocumentUploadStatus
{
    PendingUpload = 0,
    Uploaded = 1
}

public enum DrawingRevisionStatus
{
    Current = 1,
    Superseded = 2
}
public enum WorkOrderStatus
{
    Draft = 0,
    Active = 1,
    Completed = 2,
    Terminated = 3
}

public enum DprStatus
{
    Draft = 0,
    Submitted = 1,
    Verified = 2
}

public enum WeatherCondition
{
    Clear = 1,
    Cloudy = 2,
    LightRain = 3,
    HeavyRain = 4,
    ExtremeHeat = 5
}

public enum LabourTrade
{
    Mason = 1,
    Helper = 2,
    BarBender = 3,
    Carpenter = 4,
    Electrician = 5,
    Plumber = 6,
    Painter = 7,
    Welder = 8,
    Operator = 9,
    Supervisor = 10,
    Other = 99
}

public enum LabourSkillLevel
{
    Unskilled = 1,
    SemiSkilled = 2,
    Skilled = 3
}

public enum SnagSeverity
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum SnagStatus
{
    Open = 1,
    Assigned = 2,
    Rectified = 3,
    Verified = 4,
    Reopened = 5
}