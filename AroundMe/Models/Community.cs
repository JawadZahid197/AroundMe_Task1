namespace AroundMe.Models;

public record Comment(int CommentId, int UserId, string Username, string CommentText);

public record PlaceDetails(PlaceCard Place, int? Viewer, bool Liked, bool Saved, List<Comment> Comments);

public record CollectionView(List<PlaceCard> Mine, List<PlaceCard> Saved);
