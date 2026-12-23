using System.ComponentModel;

using Delopro.Bll;
using Delopro.Bll.Services;
using Delopro.Data.Entities;
using Delopro.Data.Enums;
using Delopro.Server.Enums;
using Delopro.Server.Models;

using Mapster;

using MapsterMapper;

namespace Delopro.Server.Configurations
{
    public static class MapsterConfiguration
    {
        public static void ConfigureMapster(this IServiceCollection services)
        {
            services.AddSingleton(provider =>
            {
                var cryptoService = provider.GetRequiredService<CryptoService>();
                var config = new TypeAdapterConfig();

                config.NewConfig<RegisterRequest, User>()
                    .Map(dest => dest.Nickname, src => src.Nickname)
                    .Map(dest => dest.FirstName, src => src.FirstName)
                    .Map(dest => dest.Password, src => src.Password)
                    .Ignore(dest => dest.IsConfirmed);

                config.NewConfig<Chapter, ChapterResponse>()
                    .Map(dest => dest.Themes, src =>
                        src.Themes == null
                            ? Array.Empty<ThemeResponse>()
                            : src.Themes.Select(x => new ThemeResponse
                            {
                                ThemeId = x.ThemeId,
                                UserId = x.UserId,
                                ChapterId = x.ChapterId,
                                ThemeTitle = x.ThemeTitle,
                                Content = x.Content,
                                DateCreated = x.DateCreated,
                                DateDeleted = x.DateDeleted
                            }).ToArray());

                config.NewConfig<Chapter, ChapterNode>()
                    .Map(dest => dest.Key, src => $"{src.ChapterId}")
                    .Map(dest => dest.Label, src => src.ChapterTitle)
                    .Map(dest => dest.Children, src =>
                        src.Themes == null
                            ? Array.Empty<ThemeNode>()
                            : src.Themes.Select(x => new ThemeNode
                            {
                                Key = $"{x.ChapterId}-{x.ThemeId}",
                                Label = x.ThemeTitle,
                                Data = $"/chapters/{x.ChapterId}/themes/{x.ThemeId}"
                            }).ToArray());

                config.NewConfig<ChapterUpdateRequest, Chapter>()
                    .Ignore(dest => dest.Themes);

                config.NewConfig<ThemeUpdateRequest, Theme>()
                    .Map(dest => dest.Content, src => src.Content != null ? src.Content.Replace("&nbsp;", " ") : null);

                config.NewConfig<ThemeCreateRequest, Theme>()
                    .Map(dest => dest.Content, src => src.Content != null ? src.Content.Replace("&nbsp;", " ") : null);

                config.NewConfig<MessageForm, Message>();

                config.NewConfig<Message, MessageResponse>()
                    .Map(dest => dest.Contacts, src => GetContacts(src.Email, src.Phone));

                config.NewConfig<User, UserShortResponse>()
                    .Map(dest => dest.Email, src => cryptoService.Decrypt(src.Email))
                    .Map(dest => dest.Roles, src =>
                        src.UserRoles != null
                            ? string.Join(", ", src.UserRoles.Select(x => GetEnumDescription((UserRoleType)x.RoleId)))
                            : "")
                    .Map(dest => dest.Status, src => src.IsDeleted
                        ? UserStatus.Deleted
                        : (src.IsConfirmed ? UserStatus.Confirmed : UserStatus.NotConfirmed))
                    .Map(dest => dest.AvatarPath, src => GetFullAvatarPath(src.AvatarPath))
                    .Map(dest => dest.FullName, src => GetFullName(src, cryptoService));

                config.NewConfig<User, UserLongResponse>()
                    .Map(dest => dest.FirstName, src => cryptoService.Decrypt(src.FirstName))
                    .Map(dest => dest.LastName, src => cryptoService.Decrypt(src.LastName))
                    .Map(dest => dest.Email, src => cryptoService.Decrypt(src.Email))
                    .Map(dest => dest.Phone, src => cryptoService.Decrypt(src.Phone))
                    .Map(dest => dest.AvatarPath, src => GetFullAvatarPath(src.AvatarPath))
                    .Map(dest => dest.Status, src => src.IsDeleted
                        ? UserStatus.Deleted
                        : (src.IsConfirmed ? UserStatus.Confirmed : UserStatus.NotConfirmed));

                config.NewConfig<User, AccountResponse>()
                    .Map(dest => dest.FirstName, src => cryptoService.Decrypt(src.FirstName))
                    .Map(dest => dest.LastName, src => cryptoService.Decrypt(src.LastName))
                    .Map(dest => dest.Email, src => cryptoService.Decrypt(src.Email))
                    .Map(dest => dest.Phone, src => cryptoService.Decrypt(src.Phone))
                    .Map(dest => dest.BirthDate, src => src.BirthDate != null ? ((DateTime)src.BirthDate).ToShortDateString() : null)
                    .Map(dest => dest.RegisterDate, src => src.RegisterDate != null ? ((DateTime)src.RegisterDate).ToShortDateString() : null)
                    .Map(dest => dest.AvatarPath, src => GetFullAvatarPath(src.AvatarPath))
                    .Map(dest => dest.Roles, src =>
                        src.UserRoles != null
                            ? src.UserRoles.Select(x => GetEnumDescription((UserRoleType)x.RoleId))
                            : Enumerable.Empty<string?>());

                config.NewConfig<AccountUpdateRequest, User>()
                    .Map(dest => dest.FirstName, src => cryptoService.Encrypt(src.FirstName))
                    .Map(dest => dest.LastName, src => cryptoService.Encrypt(src.LastName))
                    .Map(dest => dest.Email, src => cryptoService.Encrypt(src.Email))
                    .Map(dest => dest.Phone, src => cryptoService.Encrypt(src.Phone));

                config.NewConfig<Comment, CommentResponse>()
                    .Map(dest => dest.Nickname, src => src.User == null ? null : src.User.Nickname)
                    .Map(dest => dest.AvatarPath, src => src.User == null ? null : GetFullAvatarPath(src.User.AvatarPath));

                config.Compile();
                return config;
            });

            services.AddScoped<IMapper, ServiceMapper>();
        }

        private static string? GetFullName(User? user, CryptoService cryptoService)
        {
            return (user?.FirstName, user?.LastName) switch
            {
                (var x, var y) when !string.IsNullOrEmpty(x) && !string.IsNullOrEmpty(y) => $"{cryptoService.Decrypt(x)} {cryptoService.Decrypt(y)}",
                (var x, var y) when !string.IsNullOrEmpty(x) && string.IsNullOrEmpty(y) => cryptoService.Decrypt(x),
                (var x, var y) when string.IsNullOrEmpty(x) && !string.IsNullOrEmpty(y) => cryptoService.Decrypt(y),
                _ => null
            };
        }

        private static string? GetFullAvatarPath(string? avatarPath) =>
            avatarPath is null ? null : (ConfigurationHelper.IsDevelopment ? $"/src/assets/avatars/{avatarPath}" : $"/avatars/{avatarPath}");

        private static string? GetContacts(string? email, string? phone)
        {
            return (email, phone) switch
            {
                (var e, var p) when !string.IsNullOrEmpty(e) && !string.IsNullOrEmpty(p) => $"Email: {e}\n\rТел.: {p}",
                (var e, var p) when string.IsNullOrEmpty(e) && !string.IsNullOrEmpty(p) => $"Тел.: {p}",
                (var e, var p) when !string.IsNullOrEmpty(e) && string.IsNullOrEmpty(p) => $"Email: {e}",
                _ => null
            };
        }

        private static string? GetEnumDescription(Enum value)
        {
            var field = value.GetType().GetField(value.ToString());
            var attribute = field != null ? (DescriptionAttribute?)Attribute.GetCustomAttribute(field, typeof(DescriptionAttribute)) : null;
            return attribute == null ? value.ToString() : attribute.Description;
        }
    }
}
