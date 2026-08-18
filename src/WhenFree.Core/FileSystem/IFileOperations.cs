namespace WhenFree.Core.FileSystem;

public interface IFileOperations
{
    bool Exists(string path);
    void DeleteToRecycleBin(string path);
    void Move(string source, string destination);
}
