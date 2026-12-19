using Core.Enum;


namespace Core.Entities
{
    
    public class Folder
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; }
        public string Path { get; set; }
        public string Description { get; set; }
        public string Author { get; set; }
        public Guid? ParentId { get; set; }

    }
}
