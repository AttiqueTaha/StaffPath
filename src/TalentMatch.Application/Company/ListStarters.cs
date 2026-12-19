namespace TalentMatch.Application.Company;

// Lists to begin with, so a new company doesn't start from an empty page. They are copied into the
// company's own list once and can be changed freely after that.
public static class ListStarters
{
    public static IReadOnlyDictionary<string, string[]> For(ListKind kind) => kind switch
    {
        ListKind.Categories => Categories,
        ListKind.Departments => Departments,
        _ => JobTypes,
    };

    private static readonly Dictionary<string, string[]> JobTypes = new()
    {
        ["Common job types"] = ["Full-time", "Part-time", "Hourly", "Temporary", "Project", "Internship"],
    };

    private static readonly Dictionary<string, string[]> Departments = new()
    {
        ["Common departments"] = ["Management", "Human Resources", "Finance", "Sales", "Marketing", "Operations", "IT", "Customer Support"],
    };

    private static readonly Dictionary<string, string[]> Categories = new()
    {
        ["Software and IT"] =
        [
            "Backend Developer", "Frontend Developer", "Full Stack Developer", "Mobile Developer", ".NET Developer", "Java Developer",
            "Python Developer", "WordPress Developer", "Data Engineer", "DevOps Engineer", "QA Engineer", "Designer", "Project Manager", "Other",
        ],
        ["Office and business"] =
        [
            "Accountant", "Administrator", "Customer Support", "HR Officer", "Marketing Specialist", "Office Manager",
            "Sales Representative", "Other",
        ],
        ["Shops and hospitality"] =
            ["Cashier", "Chef", "Cleaner", "Delivery Driver", "Receptionist", "Sales Assistant", "Store Manager", "Waiter", "Warehouse Worker", "Other"],
        ["Healthcare"] =
            ["Care Assistant", "Dentist", "Doctor", "Lab Technician", "Medical Secretary", "Nurse", "Pharmacist", "Physiotherapist", "Other"],
        ["Trades and construction"] =
            ["Carpenter", "Electrician", "Foreman", "Labourer", "Mechanic", "Painter", "Plumber", "Site Engineer", "Welder", "Other"],
    };
}
