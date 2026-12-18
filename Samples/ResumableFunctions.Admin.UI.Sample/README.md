# ResumableFunctions.Admin.UI.Sample

From the repository root, run

```sh
dotnet run --project Samples/ResumableFunctions.Admin.UI.Sample
```

Open [the local dashboard](http://localhost:5000/admin). The sample starts the in-process workers, creates a SQLite database and registers the Review workflow. Use a dedicated sample database. This development host enables writes without authentication.

1. Open **Definitions**, then **View definition** for Review v1.
2. Start an instance with `{"Subject":"Invoice 42"}`.
3. Select **Decision**, enter `{"Approved":true}` and dispatch the signal.
4. Check the completed status and open **View Trace** to see the processed signal.
5. Start another review with a different subject to try termination.

Set `ConnectionStrings__ResumableFunctions` to change the SQLite file, `Admin__RoutePrefix` to change the path or `Admin__EnableWriteActions=false` to disable UI writes. The sample still initializes its database and runs workers in that mode. For a monitoring-only host, see the [module documentation](../../Operations/ResumableFunctions.Admin.UI/README.md).
