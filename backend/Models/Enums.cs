namespace Backend.Models;

public enum Role { User, Mod, Admin }
public enum ReportStatus { Open, Resolved, Dismissed }
public enum ModerationAction
{
    DeletePost, DeleteReply, BanAccount, RevokeBan, ResolveReport, DismissReport, ChangeRole
}
public enum DeleteActor { Self, Mod, AccountDeleted }