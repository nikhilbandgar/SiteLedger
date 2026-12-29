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