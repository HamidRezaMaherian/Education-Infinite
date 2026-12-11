# Identity unit tests

Run the isolated suite from the repository root:

```powershell
dotnet test tests/Identity.UnitTests/Identity.UnitTests.csproj --settings tests/Identity.UnitTests/coverage.runsettings --collect:"XPlat Code Coverage" --results-directory TestResults/identity-unit
```

The four cases exercise instructor profile mapping in both directions, preserving the identity of an existing instructor on update, and profile claim selection through the public profile-service entry point. The claim cases use mock services, cover multiple values for one requested claim, and check an empty request. The suite does not start the Identity host or need signing material, a database, or external services.

The local run passed all four cases. Coverage for DefaultMapper and CustomProfileService was 7 of 7 executable lines. Coverlet reported no measurable branches in that scope. This is a targeted measurement.

Instructor lookup remains for a separate isolated integration fixture. The controller uses asynchronous EF queries, so a plain in-memory list would not exercise its query contract. Login, registration and persistence are outside this package.
