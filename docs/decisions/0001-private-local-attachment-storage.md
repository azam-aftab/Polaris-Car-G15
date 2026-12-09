# 0001 – Private local attachment storage
Status: Accepted

Context: The MVP runs on a developer machine and requires attachment bytes to stay private, outside the web root, and downloadable only through authorized API routes.

Decision: Store files under the current user's local application data directory at `Polaris/Car/Attachments`, behind the `IAttachmentStore` abstraction. Store paths contain only the CAR ID and attachment ID. The developer account's filesystem permissions protect the directory; the developer must keep the machine's disk encrypted.

Consequences: Attachment storage is local to the developer account and is not shared or backed up by the application. Changing the storage provider requires only another `IAttachmentStore` implementation and configuration.
