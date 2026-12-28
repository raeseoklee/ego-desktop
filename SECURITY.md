# Security considerations

Treat access to the MCP server as permission to run programs with your Windows account. Connect only trusted local clients and review tool requests. There is no network listener. Child sessions separate input but share account privileges. Startup apps may run again and single-instance apps can affect an existing session. Do not use a child session to inspect untrusted binaries.

The worker starts through a temporary interactive Task Scheduler task. It verifies the process session before acting. The exclusive file lock coordinates cooperating workers and manual control. It is not a security boundary. A takeover cannot undo actions already submitted to an app.

The execution directory can contain full child-screen images, UI text, application paths, documents, and diagnostic logs. Step arguments are staged on disk until cleanup. Crashes may leave files or temporary tasks behind. Keep the checkout private, avoid secrets in commands, and review all evidence before sharing. Never attach unredacted customer data to issues.

For sensitive reports, contact the maintainer privately before posting technical details.
