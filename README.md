# CleanupByAge
[![Build Status](https://github.com/mikefourie/CleanupByAge/workflows/.NET/badge.svg)](https://github.com/mikefourie/CleanupByAge/actions)


# Introduction 
Use this to scan a set of given paths and delete files by last write date. Folders left empty are removed too.

Deleted files do not go to the Recycle Bin, so start with a dry run.

# Usage
Requires the .NET 11 runtime, or the .NET 11 SDK to build.

Preview what would be deleted:
```
CleanupByAge -p "C:\Temp\Builds" -d 30 --dryrun --verbose
```

Delete files last written more than 30 days ago from two paths, in parallel:
```
CleanupByAge -p "C:\Temp\Builds" "D:\Drop Folder" -d 30 -m
```

| Option | Description | Default |
|---|---|---|
| `-p`, `--paths` | Paths to process, separated by spaces or commas. Required. | |
| `-d`, `--days` | Delete files last written more than this many days ago. `0` deletes files of any age. | 90 |
| `-f`, `--dryrun` | Show what would happen without deleting anything. | Off |
| `-v`, `--verbose` | List each file. | Off |
| `-m`, `--multithread` | Process the paths in parallel. Has no effect with a single path. | Off |
| `--help` | Show the options. | |
| `--version` | Show the version. | |

# What gets deleted
- Only the folders inside each path are cleaned. **Files directly in the path are never deleted.** For example, with `-p C:\Temp`, `C:\Temp\old.log` is kept and `C:\Temp\Logs\old.log` is deleted.
- Empty folders are removed whatever their age, except those directly inside the path.
- Junctions and symbolic links to folders are skipped.
- Read-only files, and files that are in use, are reported as errors and kept on Windows.

# Paths
- Quote paths that contain spaces.
- Do not end a quoted path with a backslash. Windows reads `\"` as a literal quote, so the options after it are lost.
- A path that contains a comma works as long as the folder exists. If it does not, the value is split at the comma and each part is processed as its own path.

# Exit codes
| Code | Meaning |
|---|---|
| 0 | Success |
| 1 | Invalid arguments |
| 2 | Finished, but something could not be scanned or deleted |

# Build and test
```
dotnet build
dotnet test
```
