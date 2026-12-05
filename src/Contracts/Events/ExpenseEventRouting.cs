namespace Contracts.Events;

public static class ExpenseEventRouting
{
    public const string Exchange = "expense.events";

    public const string Created = "expense.created";
    public const string StepApproved = "expense.step-approved";
    public const string Approved = "expense.approved";
    public const string Rejected = "expense.rejected";
    public const string UserAdded = "expense.user-added";
    public const string UserRolesChanged = "expense.user-roles-changed";

    public static string RoutingKeyFor(IntegrationEvent integrationEvent) => integrationEvent switch
    {
        ExpenseCreated => Created,
        ExpenseStepApproved => StepApproved,
        ExpenseApproved => Approved,
        ExpenseRejected => Rejected,
        UserAddedToTenant => UserAdded,
        global::Contracts.Events.UserRolesChanged => UserRolesChanged,
        _ => throw new ArgumentOutOfRangeException(nameof(integrationEvent), integrationEvent.GetType().Name, "Routing key tanımlı değil.")
    };
}
