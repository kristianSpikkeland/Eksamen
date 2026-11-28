namespace CourseAPI.Services.Validation
{
    // Course
    public enum UpdateStatus { NotOwner, CanNotChangeCapacity, CourseNotFound, Success }
    public enum DeleteStatus { CourseNotFound, NotOwner, ActiveRegistrations, Success }


    // Registration
    public enum CancelRegistrationStatus { Success, AlreadyCancelled, NotOwner, NoRegistration }


    // User
    public enum CreateUserStatus { UserAlreadyExists, Success }
    public enum LoginResult { Success, InvalidCredentials }
}
