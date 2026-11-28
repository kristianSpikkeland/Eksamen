namespace CourseAPI.Services.Validation
{
    public enum UpdateStatus { NotOwner, CanNotChangeCapacity, CourseNotFound, Success }

    public enum DeleteStatus { CourseNotFound, NotOwner, ActiveRegistrations, Success }

    public enum CancelRegistrationStatus { Success, AlreadyCancelled, NotOwner, NoRegistration }

}
