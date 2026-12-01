namespace CourseAPI.Services.Validation
{
    // Course
    public enum UpdateCourseStatus { NotOwner, CanNotChangeCapacity, CourseNotFound, Success }
    public enum DeleteCourseStatus { CourseNotFound, NotOwner, ActiveRegistrations, Success }



    // Registration
    public enum CancelRegistrationStatus { Success, AlreadyCancelled, NotOwner, NoRegistration }
    public enum RegistrationResult { Success, NoCourse, FullyBooked, AlreadyRegistered, NotPublished, AlreadyStarted }


    // User
    public enum CreateUserStatus { UserAlreadyExists, Success }
    public enum LoginResult { Success, InvalidCredentials }
}
