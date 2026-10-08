using WildTracker.Contracts.Requests;

namespace WildTracker.Integration.Tests.API.Builders;

public sealed class RegisterRequestBuilder
{
    private string _firstName = "Integration";
    private string _lastName = "Tester";
    private string _email = Unique.Email();
    private string _password = "Password123!";

    public RegisterRequestBuilder WithFirstName(string n) { _firstName = n; return this; }
    public RegisterRequestBuilder WithLastName(string n)  { _lastName = n;  return this; }
    public RegisterRequestBuilder WithEmail(string e)     { _email = e;     return this; }
    public RegisterRequestBuilder WithPassword(string p)  { _password = p;  return this; }

    public RegisterRequest Build() => new()
    {
        FirstName = _firstName,
        LastName  = _lastName,
        Email     = _email,
        Password  = _password,
    };
}
