using ChatConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace ChatConnect.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageReaction> Reactions => Set<MessageReaction>();
    public DbSet<Call> Calls => Set<Call>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<StarredMessage> Stars => Set<StarredMessage>();
    public DbSet<UserBlock> Blocks => Set<UserBlock>();
}
