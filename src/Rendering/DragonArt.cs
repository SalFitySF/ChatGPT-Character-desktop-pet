using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

internal sealed class DragonArt : FrameworkElement
{
    public const double BodyWidth = 234;
    public const double ArtWidth = BodyWidth + 168;
    public const double ArtHeight = 324;
    internal const double DissolveFeather = 18;
    internal const double AttackWingLength = 2.65;
    private const double AttackWingDownPose = -.73;
    private const double AttackWingUpPose = .72;
    private const double AttackWingHoldPose = (AttackWingDownPose + AttackWingUpPose) / 2;
    private const double AttackWingFoldEase = .52;
    private const double SpriteScale = .207;
    internal const int SpriteWidth = 1049;
    private const int SpriteHeight = 1500;
    private static readonly Rect SpriteRect = new(0, 0, SpriteWidth, SpriteHeight);
    // The mirrored tip stays in place while the root leans into the right hairline's shallower curve.
    private const double RightHornRootLean = .044;
    private const double HornTipHeight = 96;
    private static readonly Matrix RightHornPlacement = new(-1, 0, -RightHornRootLean, 1,
        SpriteWidth + RightHornRootLean * HornTipHeight, 0);
    private static readonly Vector ArtworkInset = new((ArtWidth - SpriteWidth * SpriteScale) / 2,
        (ArtHeight - SpriteHeight * SpriteScale) / 2);
    private static readonly SpriteArtwork Sprite = SpriteArtwork.Load(SpriteWidth, SpriteHeight);
    internal static (double Left, double Right) RestingHorizontalBounds =>
        (ArtworkInset.X + Sprite.OpaqueHorizontalBounds.Left * SpriteScale,
            ArtworkInset.X + Sprite.OpaqueHorizontalBounds.Right * SpriteScale);
    private static readonly Brush Ink = Color("#28203D");
    private static readonly Brush Face = Color("#FDF0EA");
    private static readonly Matrix LeftEarReflection = new(-1, 0, 0, 1, SpriteWidth, 0);
    private static readonly Geometry LeftEarExposure = Shape(
        "M 182,448 L 283,448 C 298,476 297,498 290,520 C 284,537 281,554 294,574 L 311,604 182,604 Z");

    // Follow the channel between the tail and the back hair into the gown seam.
    private static readonly Geometry TailMask = Shape(
        "M 880,910 L 1049,910 1049,1333 838,1333 " +
        "C 828,1327 817,1322 818,1314 Q 815,1284 802,1260 " +
        "Q 783,1233 775,1204 Q 768,1168 756,1161 " +
        "C 767,1149 776,1138 785,1126 Q 781,1120 779,1115 " +
        "C 791,1108 800,1111 809,1111 C 821,1111 830,1100 838,1101 Q 844,1102 846,1106 " +
        "C 849,1095 852,1078 858,1071 Q 864,1067 870,1073 " +
        "C 879,1052 881,1037 880,1031 Q 879,1025 886,1027 " +
        "C 882,996 869,966 858,950 Q 847,933 860,926 Z");
    private static readonly Geometry TailRoot = Shape(
        "M 778,1129 C 794,1123 804,1128 822,1132 Q 840,1128 853,1119 " +
        "C 877,1135 894,1162 900,1191 C 909,1241 872,1301 813,1320 " +
        "C 778,1317 743,1282 729,1232 Q 714,1186 745,1149 Q 760,1136 778,1129 Z");
    // This serrated edge belongs to the tail, while the dark seam to its left belongs to the gown.
    private static readonly Geometry TailOutlineAtRoot = Shape(
        "M 786,1105 L 930,1058 930,1139 840,1139 Q 815,1138 795,1130 " +
        "Q 790,1128 787,1120 Z");
    private static readonly Geometry GownEdge = Shape(
        "M 756,1161 C 767,1190 776,1220 796,1250 Q 809,1272 818,1318");
    private static readonly Geometry LeftWing = Shape(
        "M 292,629 C 303,625 308,627 307,635 C 300,650 295,666 302,681 " +
        "C 309,698 321,708 344,709 L 345,726 Q 316,749 304,780 " +
        "C 276,776 250,801 239,827 Q 233,837 230,823 C 224,791 215,778 194,777 " +
        "C 162,777 134,792 112,813 Q 104,825 107,810 C 133,733 204,676 292,629 Z");
    private static readonly Geometry RightWing = Shape(
        "M 726,630 C 718,634 725,643 729,654 C 740,683 719,706 699,705 " +
        "L 696,720 Q 730,748 744,782 C 770,779 792,802 805,823 Q 810,832 815,823 " +
        "C 817,803 827,780 845,777 C 879,769 912,791 924,808 Q 936,824 928,796 " +
        "C 900,719 817,663 742,634 Q 733,627 726,630 Z");
    private static readonly Geometry WingCutout = Union(LeftWing, RightWing,
        LeftWing.GetWidenedPathGeometry(new Pen(Brushes.Black, 11)),
        RightWing.GetWidenedPathGeometry(new Pen(Brushes.Black, 11)));
    private static readonly Geometry CowlickMask = Shape(
        "M 510,211 C 469,199 432,181 420,153 C 405,120 425,86 456,64 " +
        "C 500,33 550,31 585,56 C 605,70 621,100 599,121 " +
        "C 595,99 581,83 560,80 C 534,76 514,92 501,110 " +
        "C 477,144 469,180 510,211 Z");
    private static readonly Geometry CowlickCutout = Union(CowlickMask,
        CowlickMask.GetWidenedPathGeometry(new Pen(Brushes.Black, 9)));
    private static readonly Geometry LeftEar = Shape(
        "M 225,534 C 232,523 253,515 274,511 C 270,527 272,544 280,561 Q 250,555 229,541 Z");
    private static readonly Geometry RightEar = Shape(
        "M 750,507 C 775,509 800,517 816,525 Q 825,532 816,539 C 803,549 777,559 754,565 Q 758,534 750,507 Z");
    private static readonly Geometry LeftEarCutout = Union(LeftEar,
        LeftEar.GetWidenedPathGeometry(new Pen(Brushes.Black, 13)));
    private static readonly Geometry RightEarCutout = Union(RightEar,
        RightEar.GetWidenedPathGeometry(new Pen(Brushes.Black, 13)));
    private static readonly Geometry Horn = Shape(
        "M 273,92 C 327,88 372,143 367,192 Q 372,219 350,248 Q 360,275 336,316 " +
        "L 288,391 Q 246,382 218,349 Q 190,320 199,286 Q 194,260 221,236 Q 210,216 242,184 Q 273,140 273,92 Z");
    private static readonly Geometry Horns = Union(Horn, Mirrored(Horn));
    private static readonly Geometry BroochMask = Shape(
        "M 703,413 Q 706,395 727,387 Q 752,370 777,389 Q 802,379 808,408 " +
        "Q 811,431 796,447 Q 797,475 768,478 Q 742,488 715,464 Q 694,451 703,413 Z");
    private static readonly Geometry TasselMask = Combine(GeometryCombineMode.Exclude, Shape(
        "M 727,455 L 755,455 Q 760,479 753,496 Q 758,502 753,513 " +
        "Q 757,522 753,530 Q 760,541 755,549 Q 763,573 771,617 " +
        "Q 753,629 719,620 Q 723,584 732,548 Q 728,538 733,530 " +
        "Q 729,519 733,510 Q 725,498 732,491 Q 725,478 727,455 Z"), BroochMask);
    private static readonly Geometry TasselCutout = Union(TasselMask,
        TasselMask.GetWidenedPathGeometry(new Pen(Brushes.Black, 9)));
    // Preserve the palette and the original facial and garment line work on a clean foreground plate.
    private static readonly Geometry HornArtwork = Union(Horns,
        Horns.GetWidenedPathGeometry(new Pen(Brushes.Black, 12)));
    private static readonly Geometry FaceAndFrontLocks = Shape(
        "M 508,226 C 462,210 421,247 369,286 C 330,318 307,366 269,404 " +
        "C 237,435 205,459 178,443 Q 180,478 222,474 Q 255,475 281,449 " +
        "C 275,474 273,501 274,524 C 275,557 292,590 338,606 " +
        "Q 373,595 413,622 C 449,640 489,651 525,648 Q 577,651 620,627 " +
        "Q 648,607 685,607 Q 697,602 709,597 C 737,575 754,543 746,516 " +
        "C 740,476 775,498 807,499 Q 837,513 866,483 C 844,484 818,475 805,457 " +
        "C 817,426 798,389 764,372 Q 743,358 727,363 " +
        "C 702,333 683,304 642,274 C 602,238 550,210 508,226 Z");
    private static readonly Geometry DressAndHands = Shape(
        "M 487,632 L 562,632 579,657 Q 606,663 622,682 Q 638,700 647,731 " +
        "C 649,767 658,792 675,815 C 692,840 715,868 735,897 Q 755,912 768,932 Q 777,949 754,964 " +
        "C 780,998 801,1039 821,1071 Q 832,1091 790,1114 Q 804,1124 786,1141 " +
        "L 822,1310 Q 821,1326 785,1340 L 877,1410 812,1460 172,1460 133,1409 223,1339 " +
        "Q 177,1329 177,1306 Q 210,1219 244,1149 L 262,1127 Q 226,1111 213,1091 " +
        "C 227,1049 253,1000 277,957 Q 285,938 309,913 " +
        "Q 316,896 294,916 Q 308,885 342,852 C 373,819 389,781 413,743 " +
        "Q 422,692 457,667 L 480,657 Z");
    private static readonly Geometry EarRootCutout = Shape(
        "M 291,503 L 307,513 324,576 292,571 Z M 729,521 L 769,513 764,565 730,571 Z");
    private static readonly Geometry AccessoryCutouts =
        Union(TailMask, WingCutout, CowlickCutout, LeftEarCutout, RightEarCutout, EarRootCutout, BroochMask, TasselCutout);
    private static readonly Geometry HeadMask = Combine(GeometryCombineMode.Exclude,
        Union(HornArtwork, FaceAndFrontLocks), AccessoryCutouts);
    private static readonly Geometry OldShoulderCurls = Shape(
        "M 409,620 C 435,636 449,663 426,704 C 416,728 403,753 404,783 " +
        "C 391,810 369,833 336,836 Q 344,802 377,756 Q 408,721 413,673 Z " +
        "M 637,620 C 615,636 601,664 623,704 C 633,728 646,753 645,783 " +
        "C 661,812 684,835 712,836 Q 706,804 672,756 Q 641,721 636,673 Z");
    // Keep the garment side of each sleeve seam as the old, baked curls are cut away.
    private static readonly Geometry SleeveSeams = Shape(
        "M 411,752 C 405,763 397,776 388,794 C 380,809 369,817 354,836 " +
        "Q 330,865 314,885 L 343,888 439,783 429,744 Z " +
        "M 643,748 C 644,761 652,775 659,788 C 666,801 672,812 682,823 " +
        "C 688,831 696,840 705,850 Q 721,871 741,891 L 711,898 610,786 611,744 Z");
    private static readonly Geometry DressMask = Combine(GeometryCombineMode.Exclude,
        Union(Combine(GeometryCombineMode.Exclude, DressAndHands, OldShoulderCurls), SleeveSeams), AccessoryCutouts);
    private static readonly Geometry BodyMask = Union(HeadMask, DressMask);
    // The same contours keep both expressions underneath the foreground locks.
    private static readonly Geometry ExposedFace = Shape(
        "M 377,486 Q 380,464 389,439 Q 390,461 405,473 " +
        "C 409,443 422,401 445,366 C 441,404 451,449 484,481 " +
        "Q 471,464 475,448 Q 489,472 503,485 Q 505,498 492,513 Q 505,510 523,498 " +
        "Q 539,507 553,508 Q 541,496 534,481 Q 546,463 554,435 Q 554,456 563,478 " +
        "C 565,447 570,406 573,367 Q 590,422 635,456 L 627,440 Q 648,464 667,477 " +
        "C 672,505 656,541 628,555 L 650,561 Q 643,582 621,592 L 627,600 " +
        "C 588,623 467,648 410,598 L 423,590 Q 404,583 394,558 L 415,552 " +
        "C 390,537 376,513 377,486 Z");
    private static readonly Geometry Eyes = Shape(
        "M 352,490 Q 374,490 391,471 L 402,471 L 403,456 Q 411,465 423,463 " +
        "C 452,459 477,472 493,499 L 485,506 C 485,534 463,552 446,552 Q 408,557 389,529 " +
        "Q 372,515 370,507 Z M 552,504 Q 559,473 589,462 Q 611,459 633,465 L 640,457 " +
        "L 647,469 Q 665,473 669,483 Q 684,488 693,487 L 683,505 L 665,514 " +
        "C 657,537 632,551 606,552 Q 576,552 563,527 Z");
    private static readonly Geometry BlinkLines = Shape(
        "M 384,510 Q 424,543 475,514 M 382,507 L 391,516 M 573,514 Q 617,543 668,510 M 661,517 L 673,507");
    private static readonly Geometry GlowerBrows = Shape(
        "M 405,453 Q 428,445 459,462 M 584,462 Q 610,445 635,452");
    private static readonly Geometry WingSpur = Shape(
        "M 334,713 C 286,687 236,665 173,670 Q 131,665 104,636 Q 124,639 144,628 " +
        "Q 137,603 104,576 C 196,588 255,617 296,666 Q 286,619 247,595 Q 300,607 319,651 Q 345,677 334,713 Z");
    private static readonly Geometry WingSpurLight = Shape(
        "M 316,687 C 268,639 195,629 154,635 Q 146,612 130,595 C 199,607 269,636 316,687 Z " +
        "M 314,658 Q 291,622 267,608 Q 302,620 314,658 Z");
    private static readonly Geometry RightWingSpur = Mirrored(WingSpur);
    private static readonly Geometry QuestionBrows = Shape(
        "M 402,449 Q 427,435 453,442 M 587,441 Q 612,430 638,443");
    private static readonly Geometry Sparkle = Shape("M 0,-22 Q 4,-4 18,0 Q 4,4 0,22 Q -4,4 -18,0 Q -4,-4 0,-22 Z");

    private readonly DrawingGroup drawing = new();
    private readonly DrawingGroup spark = new() { Opacity = 0 };
    private readonly DrawingGroup impact = new() { Opacity = 0 };
    private readonly MatrixTransform impactPose = new();
    private readonly CrownSweep crownSweep = new();
    private readonly HeadPetting petting = new();
    private readonly PettingFlowers flowers = new();
    private int recoilDirection;
    private bool bonkInterruptedDrag;
    private readonly DrawingGroup openingEyes;
    private readonly EyeArtwork eyeArtwork;
    private readonly DrawingGroup blush, brows, mouth;
    private readonly DrawingGroup pendantExpression = new() { Opacity = 0 };
    private readonly ArticulatedPendant pendant = new();
    private readonly DrawingGroup puzzled = new() { Opacity = 0 };
    private readonly DrawingGroup reboundMouth = new() { Opacity = 0 };
    private readonly DrawingGroup caughtExpression = new() { Opacity = 0 };
    private readonly DrawingGroup dizzyMouth = new() { Opacity = 0 };
    private readonly DrawingGroup attackShadow = new() { Opacity = 0 };
    private readonly DrawingGroup glower = new() { Opacity = 0 };
    private readonly DrawingGroup question = new() { Opacity = 0 };
    private readonly DrawingGroup fringePose = new();
    private readonly DrawingGroup wingSpurs = new() { Opacity = 0 };
    private readonly MatrixTransform bodyPose = new();
    private readonly CharacterRig rig = new();
    private readonly BodySkin bodySkin;
    private readonly ArticulatedArm rightArmRig;
    private readonly HeadSkin headSkin;
    private readonly TailEffects tailEffects;
    private readonly MatrixTransform backHairTurn = new(), faceFrontTurn = new();
    private readonly MatrixTransform leftEarTurn = new(), rightEarTurn = new();
    private readonly MatrixTransform leftHornTurn = new(), rightHornTurn = new();
    private readonly MatrixTransform cowlickTurn = new(), pendantTurn = new();
    private readonly MatrixTransform cowlickPose = new();
    private readonly MatrixTransform leftEarPose = new(), rightEarPose = new();
    private readonly MatrixTransform leftSpurPose = new(), rightSpurPose = new();
    private double headYaw, headPitch;
    private readonly TranslateTransform sparkOffset = new();
    private readonly TranslateTransform questionOffset = new(0, 40);
    private readonly Wing leftWing, rightWing;
    private readonly ArticulatedTail tail;
    private readonly SpriteMesh fringe, leftShoulder, rightShoulder;
    private readonly double[] fringeRibs;
    private readonly FringeSweep fringeSweep = new(new Rect((ArtWidth - BodyWidth) / 2, 26, BodyWidth, 287));
    private static readonly double[] ShoulderRibs = [540, 579, 631, 682, 731, 775, 816, 858];
    private readonly ReactionTimeline reactions = new();
    private readonly IdleGestures idleGestures = new(Random.Shared);
    private IdlePose idle;
    private readonly PendantClicks pendantClicks = new();
    private const double PendantExpressionFadeIn = .13;
    private const double DragFaceFade = .14;
    private const double DizzyHeadPeriod = 3;
    private const double DizzyEyeDegreesPerSecond = 95;
    private bool releasePendant;
    private double pendantDetachedAt;
    private double pendantFaceInterruptedAt = double.PositiveInfinity;
    private DragFace dragFace;
    private double dragFaceChanged = double.NegativeInfinity;
    private double dizzyStarted, dizzyUntil = double.PositiveInfinity;
    private (double Rebound, double Caught, double Dizzy) dragFaceFrom;
    private Vector gaze;
    private Vector? tailFocus;
    private double time;
    private double leftLockWind, leftLockVelocity, rightLockWind, rightLockVelocity;
    private double leftWindPending, rightWindPending, leftWindAt, rightWindAt;
    private double fringeBend, fringeVelocity, fringeTip, fringeTipVelocity;
    private double blinkStart = double.NegativeInfinity;
    private double nextBlink = 2.6 + Random.Shared.NextDouble() * 2.1;
    private double farewellSmile, farewellHeadTilt;
    private LinearGradientBrush? dissolveMask;
    private GradientStop? dissolveStopOpaque, dissolveStopClear;

    public DragonArt()
    {
        Width = ArtWidth;
        Height = ArtHeight;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
        var scene = new DrawingGroup { Transform = bodyPose };
        tail = new ArticulatedTail(RigArtwork.Get("tail"), rig.TailRoot.World);
        scene.Children.Add(tail.Drawing);
        tailEffects = new TailEffects();
        scene.Children.Add(new DrawingGroup
        {
            Transform = rig.Head.World,
            Children = { new DrawingGroup { Transform = backHairTurn,
                Children = { new ImageDrawing(HairArtwork.Back, HairArtwork.Bounds) } } }
        });
        wingSpurs.Children.Add(MakeWingSpurs(false, leftSpurPose));
        wingSpurs.Children.Add(MakeWingSpurs(true, rightSpurPose));
        var back = new DrawingGroup { Transform = rig.Torso.World, Children = { wingSpurs } };
        var wing = RigArtwork.Get("wing-left");
        var wingShade = SpriteArtwork.BuildShadow(wing.Image);
        leftWing = new Wing(wing, wingShade, false);
        rightWing = new Wing(wing, wingShade, true);
        leftWing.AddTo(back);
        rightWing.AddTo(back);
        scene.Children.Add(back);
        bodySkin = new BodySkin(RigArtwork.Get("body"));
        scene.Children.Add(bodySkin.Drawing);
        rightArmRig = new ArticulatedArm();
        scene.Children.Add(rightArmRig.BackSleeveDrawing);
        scene.Children.Add(rightArmRig.ArmDrawing);
        scene.Children.Add(rightArmRig.FrontSleeveDrawing);
        var locks = new DrawingGroup { Transform = rig.Head.World };
        leftShoulder = CreateShoulderLock(locks, false);
        rightShoulder = CreateShoulderLock(locks, true);
        scene.Children.Add(locks);
        var pose = new DrawingGroup { Transform = rig.Head.World };
        scene.Children.Add(pose);
        var ear = RigArtwork.Get("ear-right");
        pose.Children.Add(new DrawingGroup
        {
            ClipGeometry = LeftEarExposure,
            Children = { new DrawingGroup { Transform = leftEarTurn,
                Children = { new DrawingGroup { Transform = leftEarPose,
                    Children = { ear.Draw(new MatrixTransform(LeftEarReflection)) } } } } }
        });
        pose.Children.Add(new DrawingGroup { Transform = rightEarTurn, Children = { ear.Draw(rightEarPose) } });
        headSkin = new HeadSkin(RigArtwork.Get("head"));
        pose.Children.Add(headSkin.Drawing);
        blush = RigArtwork.Get("blush").Draw();
        brows = RigArtwork.Get("brows").Draw();
        mouth = RigArtwork.Get("mouth").Draw();
        var faceFront = new DrawingGroup { Transform = faceFrontTurn };
        faceFront.Children.Add(blush);
        faceFront.Children.Add(brows);
        faceFront.Children.Add(mouth);
        pose.Children.Add(faceFront);
        eyeArtwork = new EyeArtwork(SpriteWidth);
        openingEyes = eyeArtwork.Open;
        pose.Children.Add(openingEyes);
        pose.Children.Add(eyeArtwork.Dizzy);
        pose.Children.Add(eyeArtwork.Blink.Drawing);
        pose.Children.Add(eyeArtwork.Happy);
        pose.Children.Add(eyeArtwork.Squeezed);

        var surprisedMouth = new GeometryDrawing(Color("#D88B9C"), new Pen(Color("#6E4A55"), 3),
            new EllipseGeometry(new Point(525, 582), 8, 10));
        surprisedMouth.Freeze();
        puzzled.Children.Add(surprisedMouth);
        puzzled.Children.Add(new GeometryDrawing(null, new Pen(Color("#A47789"), 4) { StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round }, QuestionBrows));
        faceFront.Children.Add(puzzled);
        AddExpressions(faceFront);
        pose.Children.Add(eyeArtwork.Glow);
        pendantExpression.Children.Add(RigArtwork.Get("pendant-brow-left").Draw());
        pendantExpression.Children.Add(RigArtwork.Get("pendant-brow-right").Draw());
        pendantExpression.Children.Add(RigArtwork.Get("pendant-mouth").Draw());
        faceFront.Children.Add(pendantExpression);
        reboundMouth.Children.Add(surprisedMouth);
        caughtExpression.Children.Add(RigArtwork.Get("pendant-brow-left").Draw());
        caughtExpression.Children.Add(RigArtwork.Get("pendant-brow-right").Draw());
        caughtExpression.Children.Add(RigArtwork.Get("mouth-caught").Draw());
        dizzyMouth.Children.Add(RigArtwork.Get("mouth-dizzy").Draw());
        faceFront.Children.Add(reboundMouth);
        faceFront.Children.Add(caughtExpression);
        faceFront.Children.Add(dizzyMouth);
        var frontHair = RigArtwork.Get("hair-front");
        fringeRibs = [frontHair.Bounds.Top, 300, 380, 428, 463, 500, 550, 588, frontHair.Bounds.Bottom];
        fringe = CreateFringe(pose, frontHair);
        var horn = RigArtwork.Get("horn-left");
        pose.Children.Add(new DrawingGroup { Transform = leftHornTurn, Children = { horn.Draw(rig.LeftHorn.Local) } });
        pose.Children.Add(new DrawingGroup
        {
            Transform = rightHornTurn,
            Children =
            {
                new DrawingGroup
                {
                    Transform = rig.RightHorn.Local,
                    Children = { horn.Draw(new MatrixTransform(RightHornPlacement)) }
                }
            }
        });
        pose.Children.Add(new DrawingGroup { Transform = cowlickTurn, Children = { Layer(CowlickMask, cowlickPose) } });
        pose.Children.Add(new DrawingGroup { Transform = pendantTurn, Children = { pendant.Drawing } });
        spark.Transform = sparkOffset;
        spark.Children.Add(new GeometryDrawing(Color("#D6B7FF"), new Pen(Brushes.White, 4), Sparkle));
        pose.Children.Add(spark);
        impact.Transform = impactPose;
        var rays = Shape("M -52,3 L -83,-34 M -6,-14 L -16,-74 M 39,-4 L 68,-47");
        impact.Children.Add(new GeometryDrawing(null, RoundPen("#8155B0", 21), rays));
        impact.Children.Add(new GeometryDrawing(null, RoundPen("#F4DEFF", 12), rays));
        pose.Children.Add(impact);
        pose.Children.Add(question);
        MakeQuestion();
        scene.Children.Add(tailEffects.Drawing);
        scene.Children.Add(flowers.Drawing);

        var placement = Matrix.Identity;
        placement.Scale(SpriteScale, SpriteScale);
        placement.Translate(ArtworkInset.X, ArtworkInset.Y);
        drawing.Transform = new MatrixTransform(placement);
        drawing.Children.Add(scene);
    }

    public bool Trigger(Reaction value, double? clickTime = null) =>
        Trigger(value, value == Reaction.Tail ? Random.Shared.Next(100) : 0, clickTime);

    internal bool Trigger(Reaction value, int tailRoll, double? clickTime = null)
    {
        if (value is not (Reaction.None or Reaction.Notice))
            idleGestures.Yield(time, immediate: value == Reaction.Bonk);
        bool faceAllowed = value == Reaction.Bonk || dragFace != DragFace.Dizzy &&
            (value != Reaction.Horn || (dragFace == DragFace.None && PendantAvailable));
        if (value == Reaction.Tail) value = ReactionTimeline.ChooseTail(tailRoll);
        var spec = ReactionTimeline.Spec(value);
        if ((spec.Retriggerable & PetParts.Pendant) != 0)
        {
            double clicked = clickTime ?? time;
            switch (pendantClicks.Click(clicked))
            {
                case PendantClicks.Result.Ignored:
                    return false;
                case PendantClicks.Result.Swing:
                    pendant.Swing(clicked);
                    return true;
                case PendantClicks.Result.Detach:
                    releasePendant = true;
                    pendantDetachedAt = clicked;
                    pendantFaceInterruptedAt = faceAllowed && !BonkActive ? double.PositiveInfinity : double.NegativeInfinity;
                    reactions.InterruptHornFace(clicked);
                    pendant.Drawing.Opacity = 0;
                    blinkStart = double.NegativeInfinity;
                    return true;
            }
        }
        if (!reactions.TryStart(value, time, faceAllowed)) return false;
        if (value == Reaction.Bonk)
        {
            // Consume interrupted drag/pendant faces so they cannot resume after the flinch.
            bonkInterruptedDrag = true;
            pendantFaceInterruptedAt = double.NegativeInfinity;
            ChangeDragFace(DragFace.None, time);
        }
        if (faceAllowed && (spec.Parts & PetParts.Face) != 0)
        {
            nextBlink = Math.Max(nextBlink, time + spec.Duration + .35);
            blinkStart = value == Reaction.Head ? time : double.NegativeInfinity;
        }
        return true;
    }

    internal void SetFarewell(double smile, double headTiltDegrees, double? dissolveCutY)
    {
        farewellSmile = Math.Clamp(smile, 0, 1);
        farewellHeadTilt = headTiltDegrees;
        if (dissolveCutY is not double cutY || cutY >= ArtHeight + DissolveFeather)
        {
            if (OpacityMask is not null) OpacityMask = null;
            return;
        }
        if (cutY <= -DissolveFeather)
        {
            if (OpacityMask != Brushes.Transparent) OpacityMask = Brushes.Transparent;
            return;
        }
        if (dissolveMask is null)
        {
            dissolveStopOpaque = new GradientStop(Colors.Black, 1);
            dissolveStopClear = new GradientStop(Colors.Transparent, 1);
            dissolveMask = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, ArtHeight),
                GradientStops = { dissolveStopOpaque, dissolveStopClear }
            };
        }
        dissolveStopOpaque!.Offset = (cutY - DissolveFeather) / ArtHeight;
        dissolveStopClear!.Offset = (cutY + DissolveFeather) / ArtHeight;
        if (!ReferenceEquals(OpacityMask, dissolveMask)) OpacityMask = dissolveMask;
    }

    internal void SetDisplayScale(double scale)
    {
        double pixelsPerArtworkUnit = scale * SpriteScale;
        bodySkin.SetDisplayScale(pixelsPerArtworkUnit);
        rightArmRig.SetDisplayScale(pixelsPerArtworkUnit);
        headSkin.SetDisplayScale(pixelsPerArtworkUnit);
        tail.SetDisplayScale(pixelsPerArtworkUnit);
    }


    internal bool PendantAvailable => !pendantClicks.Detached;
    private bool BonkActive => Elapsed(Reaction.Bonk) < ReactionTimeline.BonkDuration;

    internal bool TakeBonkInterruption()
    {
        bool interrupted = bonkInterruptedDrag;
        bonkInterruptedDrag = false;
        return interrupted;
    }
    internal PetSpeech Speech { get; private set; }
    internal double FringeImpulse { get; private set; }

    internal PendantLaunch? TakePendantLaunch()
    {
        if (!releasePendant) return null;
        releasePendant = false;
        var head = rig.Head.World.Matrix;
        head.Append(bodyPose.Matrix);
        head.Append(drawing.Transform.Value);
        return pendant.Detach(head);
    }

    internal void PendantLeftScreen(double now) => pendantClicks.LeftScreen(now);

    internal void SetDragFace(DragFace face, double now, double recoveryAt = double.PositiveInfinity, bool immediate = false)
    {
        if (reactions.Elapsed(Reaction.Bonk, now) < ReactionTimeline.BonkDuration)
        {
            if (face != DragFace.None) bonkInterruptedDrag = true;
            return;
        }
        ChangeDragFace(face, now, recoveryAt, immediate);
    }

    private void ChangeDragFace(DragFace face, double now, double recoveryAt = double.PositiveInfinity, bool immediate = false)
    {
        bool extendsDizziness = face == DragFace.Dizzy && double.IsFinite(dizzyUntil) && double.IsPositiveInfinity(recoveryAt);
        if (face != dragFace || extendsDizziness)
        {
            dragFaceFrom = DragFaceOpacity(now);
            dragFaceChanged = immediate ? double.NegativeInfinity : now;
            if (face == DragFace.Dizzy && dragFace != DragFace.Dizzy)
            {
                dizzyStarted = now;
                reactions.InterruptFaces(now);
                if (!PendantAvailable) pendantFaceInterruptedAt = Math.Min(pendantFaceInterruptedAt, now);
            }
            if (face != DragFace.None)
            {
                reactions.InterruptHornFace(now, immediate);
            }
            dragFace = face;
        }
        else if (immediate)
        {
            dragFaceChanged = double.NegativeInfinity;
            if (face != DragFace.None) reactions.InterruptHornFace(now, immediate: true);
        }
        if (immediate || face == DragFace.Rebound)
        {
            // Snap eyes open before freezing the rebound surface so a mid-blink pose never sticks in flight.
            blinkStart = double.NegativeInfinity;
            nextBlink = Math.Max(nextBlink, now + .65);
        }
        dizzyUntil = recoveryAt;
    }

    private (double Rebound, double Caught, double Dizzy) DragFaceOpacity(double now)
    {
        double blend = Smooth(Math.Clamp((now - dragFaceChanged) / DragFaceFade, 0, 1));
        double previous = 1 - blend;
        double dizzy = previous * dragFaceFrom.Dizzy;
        if (dragFace == DragFace.Dizzy)
        {
            // Complete the recovery fade at the release deadline.
            dizzy = (dizzy + blend) * Smooth(Math.Clamp((dizzyUntil - now) / DragFaceFade, 0, 1));
        }
        return (previous * dragFaceFrom.Rebound + (dragFace == DragFace.Rebound ? blend : 0),
            previous * dragFaceFrom.Caught + (dragFace == DragFace.Caught ? blend : 0), dizzy);
    }

    private static double FadeInterruptedFace(double now, double interruptedAt) =>
        1 - Smooth(Math.Clamp((now - interruptedAt) / PendantExpressionFadeIn, 0, 1));

    public void Advance(double now, double delta, Point? pointer, bool pointerWind = true,
        Point? pendantTarget = null, bool allowIdle = true)
    {
        time = now;
        double calm = 1 - farewellSmile;
        Point? crownPointer = pointerWind && farewellSmile == 0 ? pointer : null;
        bool priorityFace = dragFace != DragFace.None || farewellSmile > 0 || !PendantAvailable;
        petting.Advance(now, delta, crownPointer, priorityFace ||
            reactions.IsOccupied(PetParts.Face | PetParts.Tail, now));
        int sweep = crownSweep.Sample(now, crownPointer, petting.Repeating);
        if (sweep != 0 && Trigger(Reaction.Bonk)) recoilDirection = sweep;
        double affection = BonkActive ? 0 : petting.Weight;
        flowers.Update(now - petting.Started, affection);
        double wind = fringeSweep.Sample(time, pointerWind ? pointer : null);
        FringeImpulse = wind;
        if (priorityFace || affection > 0) idleGestures.Yield(now, immediate: true);
        idle = idleGestures.Advance(now, allowIdle && pointerWind && !priorityFace && affection == 0 && wind == 0);
        double bonk = Elapsed(Reaction.Bonk);
        double headElapsed = Elapsed(Reaction.Head);
        double hop = Lift(Elapsed(Reaction.Body)), headTap = Lift(headElapsed);
        double happy = Elapsed(Reaction.TailHappy);
        bool watching = idle.Action == IdleAction.Tail && happy >= ReactionTimeline.Spec(Reaction.TailHappy).Duration;
        if (watching) happy = idle.Time;
        var (rebound, caught, dizzy) = DragFaceOpacity(now);
        rebound *= calm;
        caught *= calm;
        dizzy *= calm;
        double ordinaryFace = Math.Clamp(1 - rebound - caught - dizzy, 0, 1);
        double dizzyTime = Math.Max(0, now - dizzyStarted);
        double tailAttention = watching ? idle.Weight : FadeInterruptedFace(now, reactions.FaceInterruptedAt(Reaction.TailHappy));
        double tailLook = TailLook(happy) * Math.Min(ordinaryFace, tailAttention) * calm;
        double bob = (Math.Sin(time * 2.5) * 5 - 43 * hop - 9 * headTap - 7 * Lift(Elapsed(Reaction.Notice))) * (.35 + .65 * calm);
        bodyPose.Matrix = new Matrix(1, 0, 0, 1, 0, bob);

        double wingElapsed = Elapsed(Reaction.Wing);
        double hornElapsed = Elapsed(Reaction.Horn);
        var attack = SampleAttack(hornElapsed);
        double pendantOpacity = pendantClicks.Update(now);
        Speech = CurrentSpeech(now);
        double pendantFace = Math.Min(ordinaryFace, FadeInterruptedFace(now, pendantFaceInterruptedAt)) * calm;
        double surprise = pendantFace * (1 - pendantOpacity) * Smooth(Math.Clamp((now - pendantDetachedAt) / PendantExpressionFadeIn, 0, 1));
        double hurt = Math.Min(ordinaryFace - surprise, FadeInterruptedFace(now, reactions.FaceInterruptedAt(Reaction.Bonk))) * calm;
        double pout = hurt * LayerAmount(bonk, 0, .065, .92, ReactionTimeline.BonkDuration);
        eyeArtwork.Squeezed.Opacity = hurt * LayerAmount(bonk, 0, .052, .62, .79);
        double hornFace = FadeInterruptedFace(now, reactions.FaceInterruptedAt(Reaction.Horn)) * calm;
        double coldFace = Math.Min(ordinaryFace - surprise, hornFace);
        pendant.Drawing.Opacity = pendantOpacity;
        pendantExpression.Opacity = surprise;
        double waveElapsed = Elapsed(Reaction.Wave);
        double waveLift = LayerAmount(waveElapsed, 0, .42, 2.05, 2.72) * calm;
        double waveOsc = waveElapsed is >= .30 and <= 2.25
            ? Math.Sin((waveElapsed - .30) * 11.2) * LayerAmount(waveElapsed, .30, .50, 1.95, 2.25) : 0;
        double rightForearmWave = 16.5 * waveOsc * calm;
        double waveSmile = LayerAmount(waveElapsed, .18, .28, 2.08, 2.20) * calm;

        double wingBeat = AttackWingBeat(AttackWingTime(hornElapsed, 0));
        double headShake = 2.7 * Math.Sin(dizzyTime * Math.Tau / DizzyHeadPeriod) * dizzy + farewellHeadTilt;
        double flinch = AnimateImpact(bonk, hurt);
        headShake += recoilDirection * (3.1 * flinch + 1.4 * pout);
        headShake += 3.8 * petting.Lean + affection * (1.3 + .8 * Math.Sin(time * 4.2));
        headShake -= 4.2 * waveLift;
        rig.Pose(time, delta, hop, headTap, wingBeat + WingBeat(wingElapsed), wind, tailLook, headShake, flinch, idle,
            waveLift, rightForearmWave);
        double flame = Elapsed(Reaction.TailFlame);
        double tuck = Elapsed(Reaction.Tail);
        tail.Pose(time, tuck, flame, happy, watching ? idle.Weight : 1, Math.Max(affection, 0.45 * waveLift));
        Point tailTip = tail.PosedTip;
        bodySkin.Update(rig);
        rightArmRig.Update(rig, time, delta, wind + idle.Wind, waveLift);
        tailEffects.Update(flame, tailTip);
        double flutter = 1.65 * Math.Sin(time * 3.4) * (1 - attack.Wings);
        leftWing.Move(flutter, wingElapsed, hornElapsed, idle);
        rightWing.Move(flutter, wingElapsed, hornElapsed, idle);
        GrowWingSpurs(attack.Wings, wingBeat);

        // Live2D 2.5D head yaw & pitch (follows cursor softly, plus expressive turns for tail look, waving, idle & pendant)
        var headTurn = AdvanceHeadTurn(pointer, delta, pointerWind, tailLook, tailTip, pendantTarget, surprise, waveLift, dizzy, calm);
        ApplyHeadTurn(headTurn);

        MoveHair(delta, wind, headTurn);
        AnimateCowlick(Elapsed(Reaction.Cowlick), Math.Min(ordinaryFace - surprise,
            FadeInterruptedFace(now, reactions.FaceInterruptedAt(Reaction.Cowlick))) * calm);
        pendant.Advance(delta, idle.Wind);
        AnimateEars(pout);
        double smile = Math.Max(Math.Max(affection, waveSmile), Math.Max(farewellSmile, idle.Smile));
        AnimateEyes(pointer, delta, tailLook, tailTip, pendantTarget, surprise, dizzy, smile);
        blush.Opacity = Math.Min(1, (1 - attack.Blush * coldFace) * (1 - .3 * surprise) + Math.Max(farewellSmile, 0.35 * waveSmile));
        double smallO = idle.Wonder + idle.Startled;
        mouth.Opacity = Math.Max(Math.Max(farewellSmile, waveSmile), Math.Max(0, ordinaryFace - surprise - pout - smallO - Math.Max(puzzled.Opacity, attack.Smirk * coldFace)));
        brows.Opacity = Math.Min(1, mouth.Opacity + rebound + dizzy + smallO);
        reboundMouth.Opacity = Math.Max(rebound, smallO);
        caughtExpression.Opacity = caught + pout;
        dizzyMouth.Opacity = dizzy;
        attackShadow.Opacity = attack.Shadow * coldFace;
        glower.Opacity = attack.Smirk * coldFace;
        eyeArtwork.SetExpression(attack.Eyes * coldFace, dizzy, dizzyTime * DizzyEyeDegreesPerSecond % 360, smile);
        MoveFringe(delta, wind, headTurn);

        spark.Opacity = headElapsed < .47 ? Math.Sin(Math.PI * headElapsed / .47) : 0;
        sparkOffset.X = 865;
        sparkOffset.Y = 424 - Math.Min(headElapsed, .47) * 84;
    }

    private double Elapsed(Reaction action) => reactions.Elapsed(action, time);

    private PetSpeech CurrentSpeech(double now)
    {
        if (BonkActive) return PetSpeech.Bonk;
        if (dragFace == DragFace.Dizzy) return PetSpeech.Dizzy;
        if (dragFace == DragFace.Caught) return PetSpeech.Caught;
        if (dragFace == DragFace.Rebound) return PetSpeech.Normal;
        if (!PendantAvailable && now < pendantFaceInterruptedAt) return PetSpeech.PendantLost;
        if (petting.Active) return PetSpeech.HeadPats;
        if (HasFace(Reaction.Horn)) return PetSpeech.Cold;
        if (HasFace(Reaction.Cowlick)) return PetSpeech.Cowlick;
        if (Active(Reaction.Tail)) return PetSpeech.TailHidden;
        if (Active(Reaction.TailFlame)) return PetSpeech.TailFlame;
        if (Active(Reaction.TailHappy)) return PetSpeech.TailHappy;
        return idle.Speech;

        bool Active(Reaction action) => Elapsed(action) < ReactionTimeline.Spec(action).Duration;
        bool HasFace(Reaction action) => Active(action) && now < reactions.FaceInterruptedAt(action);
    }

    private static double Lift(double elapsed) => elapsed < .62 ? Math.Sin(Math.PI * elapsed / .62) : 0;

    internal static double TailLook(double elapsed) => LayerAmount(elapsed, 0, .24, 1.85, 2.13);

    private double AnimateImpact(double elapsed, double weight)
    {
        if (elapsed >= ReactionTimeline.BonkDuration || weight == 0)
        {
            impact.Opacity = 0;
            return 0;
        }
        // A quick compression, a small overshoot and a softer settling beat.
        double drop = LayerAmount(elapsed, 0, .085, .09, .24)
            - .23 * LayerAmount(elapsed, .13, .24, .24, .38)
            + .10 * LayerAmount(elapsed, .28, .39, .39, .62);
        impact.Opacity = weight * LayerAmount(elapsed, 0, .045, .15, .34);
        double travel = 1 - Math.Pow(1 - Math.Min(1, elapsed / .34), 3);
        var matrix = Matrix.Identity;
        matrix.Scale(.52 + .58 * travel, .52 + .58 * travel);
        matrix.Rotate(-recoilDirection * (19 + 12 * travel));
        matrix.Translate(525 - recoilDirection * (91 + 38 * travel), 121 - 35 * travel);
        impactPose.Matrix = matrix;
        return drop * weight;
    }

    private void AnimateEars(double pout)
    {
        var ear = Matrix.Identity;
        ear.RotateAt(SpringAngle(Elapsed(Reaction.LeftEar), 13, 33, 5.4) - 9 * pout + idle.Ear(false), 308, 538);
        leftEarPose.Matrix = ear;
        ear = Matrix.Identity;
        ear.RotateAt(-SpringAngle(Elapsed(Reaction.RightEar), 13, 33, 5.4) + 9 * pout - idle.Ear(true), SpriteWidth - 308, 538);
        rightEarPose.Matrix = ear;
    }

    private static double SpringAngle(double elapsed, double degrees, double frequency, double damping) =>
        elapsed is >= 0 and < 1.45 ? degrees * Math.Sin(elapsed * frequency) * Math.Exp(-damping * elapsed) : 0;

    private HeadTurnPose AdvanceHeadTurn(Point? pointer, double delta, bool pointerWind, double tailLook,
        Point tailTip, Point? pendantTarget, double surprise, double waveLift, double dizzy, double calm)
    {
        double targetYaw = 0, targetPitch = 0;
        if (pointer is Point pos && pointerWind && calm > 0.05)
        {
            Vector offset = pos - new Point(ArtWidth / 2, 116);
            targetYaw = Math.Clamp(offset.X / 155.0, -0.58, 0.58);
            targetPitch = Math.Clamp(-offset.Y / 165.0, -0.38, 0.38);
        }
        if (tailLook > 0)
        {
            targetYaw += (0.85 - targetYaw) * tailLook;
            targetPitch += (-0.24 - targetPitch) * tailLook;
        }
        if (idle.Side != 0)
        {
            double sideYaw = 0.72 * Math.Sign(idle.Side);
            double sidePitch = idle.Action == IdleAction.Wings ? -0.22 : idle.Action == IdleAction.Listen ? 0.14 : 0;
            targetYaw += (sideYaw - targetYaw) * Math.Abs(idle.Side);
            targetPitch += (sidePitch - targetPitch) * Math.Abs(idle.Side);
        }
        if (idle.Nod > 0) targetPitch -= 0.42 * idle.Nod;
        if (waveLift > 0)
        {
            targetYaw += (-0.32 - targetYaw) * waveLift;
            targetPitch += (0.14 - targetPitch) * waveLift;
        }
        if (pendantTarget is Point focus && surprise > 0)
        {
            Vector offset = focus - new Point(ArtWidth / 2, 116);
            double pYaw = Math.Clamp(offset.X / 120.0, -0.85, 0.85);
            double pPitch = Math.Clamp(-offset.Y / 130.0, -0.55, 0.45);
            targetYaw += (pYaw - targetYaw) * surprise;
            targetPitch += (pPitch - targetPitch) * surprise;
        }
        if (dizzy > 0)
        {
            targetYaw *= 1 - dizzy;
            targetPitch *= 1 - dizzy;
        }
        targetYaw *= calm;
        targetPitch *= calm;

        double blend = 1 - Math.Exp(-8.5 * Math.Clamp(delta, 0, .05));
        headYaw += (Math.Clamp(targetYaw, -1, 1) - headYaw) * blend;
        headPitch += (Math.Clamp(targetPitch, -1, 1) - headPitch) * blend;
        return new HeadTurnPose(headYaw, headPitch);
    }

    private void ApplyHeadTurn(HeadTurnPose turn)
    {
        headSkin.Update(turn);
        eyeArtwork.SetHeadTurn(turn);
        backHairTurn.Matrix = turn.BackHairMatrix();
        faceFrontTurn.Matrix = turn.FeatureMatrix(new Point(525, 555), 32, 22, 0.14);
        leftEarTurn.Matrix = turn.EarMatrix(false);
        rightEarTurn.Matrix = turn.EarMatrix(true);
        leftHornTurn.Matrix = turn.HornMatrix(false);
        rightHornTurn.Matrix = turn.HornMatrix(true);
        cowlickTurn.Matrix = turn.CowlickMatrix();
        pendantTurn.Matrix = turn.PendantMatrix();
    }

    private void MoveHair(double delta, double wind, HeadTurnPose headTurn)
    {
        // The near lock catches the gust first. The far lock receives the same impulse a few frames later.
        if (wind > 0)
        {
            leftLockVelocity += 735 * wind;
            if (rightWindPending == 0) rightWindAt = time + .048;
            rightWindPending += 715 * wind;
        }
        else if (wind < 0)
        {
            rightLockVelocity += 735 * wind;
            if (leftWindPending == 0) leftWindAt = time + .048;
            leftWindPending += 715 * wind;
        }
        if (time >= leftWindAt)
        {
            leftLockVelocity += leftWindPending;
            leftWindPending = 0;
        }
        if (time >= rightWindAt)
        {
            rightLockVelocity += rightWindPending;
            rightWindPending = 0;
        }
        leftLockVelocity = Math.Clamp(leftLockVelocity, -850, 850);
        rightLockVelocity = Math.Clamp(rightLockVelocity, -850, 850);
        DampedSpring.Advance(ref leftLockWind, ref leftLockVelocity, delta, 19.5, 7.7);
        DampedSpring.Advance(ref rightLockWind, ref rightLockVelocity, delta, 18.1, 7.4);

        MoveShoulderLock(leftShoulder, RigArtwork.Get("hair-side-left").Bounds, leftLockWind + 27 * idle.Wind, 0,
            16 * headTurn.Yaw, -8 * headTurn.Pitch);
        MoveShoulderLock(rightShoulder, RigArtwork.Get("hair-side-right").Bounds, rightLockWind + 23 * idle.Wind, .65,
            10 * headTurn.Yaw, -8 * headTurn.Pitch);
    }

    private static SpriteMesh CreateShoulderLock(DrawingGroup pose, bool right)
    {
        var layer = RigArtwork.Get(right ? "hair-side-right" : "hair-side-left");
        Rect bounds = layer.Bounds;
        var rows = new SpriteMesh.Section[ShoulderRibs.Length];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = new(new Point(bounds.Left, ShoulderRibs[i]), new Point(bounds.Right, ShoulderRibs[i]));
        var mesh = new SpriteMesh(layer.Image, null, bounds, new RectangleGeometry(bounds), rows,
            seamOverlap: 3, partHit: layer.Hit);
        pose.Children.Add(mesh.Drawing);
        return mesh;
    }

    private void MoveShoulderLock(SpriteMesh mesh, Rect bounds, double gust, double phase, double turnX, double turnY)
    {
        for (int i = 0; i < ShoulderRibs.Length; i++)
        {
            double y = ShoulderRibs[i];
            double weight = Smooth(Math.Clamp((y - 600) / 240, 0, 1));
            double ambient = 2.1 * Math.Sin(time * 1.63 + phase - weight * .8);
            double displacement = (ambient + gust) * weight;
            double lift = .13 * Math.Abs(gust) * weight;
            double px = turnX * (1 - 0.35 * weight);
            double py = turnY * (1 - 0.50 * weight);
            mesh.SetSection(i, new Point(bounds.Left + displacement + px, y - lift + py),
                new Point(bounds.Right + .92 * displacement + px, y - .63 * lift + py));
        }
        mesh.Update();
    }

    private SpriteMesh CreateFringe(DrawingGroup pose, RigArtwork.Plate plate)
    {
        Rect bounds = plate.Bounds;
        var rows = new SpriteMesh.Section[fringeRibs.Length];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = new(new Point(bounds.Left, fringeRibs[i]), new Point(bounds.Right, fringeRibs[i]));
        var mesh = new SpriteMesh(plate.Image, null, bounds, new RectangleGeometry(bounds), rows,
            seamOverlap: 3, partHit: plate.Hit);
        fringePose.Children.Add(mesh.Drawing);
        pose.Children.Add(fringePose);
        return mesh;
    }

    private void MoveFringe(double delta, double wind, HeadTurnPose headTurn)
    {
        fringeVelocity = Math.Clamp(fringeVelocity + 520 * wind, -580, 580);
        fringeTipVelocity = Math.Clamp(fringeTipVelocity + 425 * wind, -500, 500);
        DampedSpring.Advance(ref fringeBend, ref fringeVelocity, delta, 24, 8);
        DampedSpring.Advance(ref fringeTip, ref fringeTipVelocity, delta, 18, 7.2);

        Rect bounds = RigArtwork.Get("hair-front").Bounds;
        double yaw = headTurn.Yaw, absYaw = Math.Abs(yaw);
        double pitchY = -15 * headTurn.Pitch;
        // Perspective squeeze on the far hairline edge while front bangs shift smoothly in +Z parallax
        double leftTurn = 24 * yaw + (yaw < 0 ? 22 * absYaw : -4 * absYaw);
        double rightTurn = 24 * yaw + (yaw > 0 ? -22 * absYaw : 4 * absYaw);
        for (int i = 0; i < fringeRibs.Length; i++)
        {
            double y = fringeRibs[i];
            double weight = Smooth(Math.Clamp((y - 374) / 167, 0, 1));
            double sway = 1.6 * Math.Sin(time * 1.63 - .4 * weight) + 11 * idle.Wind;
            double bend = (fringeBend + sway) * weight;
            double tip = (fringeTip + .84 * sway) * weight;
            double depthFactor = 0.72 + 0.28 * weight;
            fringe.SetSection(i, new Point(bounds.Left + bend + leftTurn * depthFactor, y - .12 * Math.Abs(fringeTip) * weight + pitchY * depthFactor),
                new Point(bounds.Right + tip + rightTurn * depthFactor, y - .22 * Math.Abs(fringeBend) * weight + pitchY * depthFactor));
        }
        fringe.Update();
    }

    private void AnimateCowlick(double elapsed, double faceWeight)
    {
        double wobble = elapsed is >= 0 and < 1.5 ? 14 * Math.Exp(-3.9 * elapsed) * Math.Sin(elapsed * 25) : 0;
        wobble += recoilDirection * SpringAngle(Elapsed(Reaction.Bonk), 23, 30, 6.4);
        wobble += 7 * idle.Wind + 8 * petting.Lean;
        if (idle.Action == IdleAction.Doze) wobble += idle.Weight * SpringAngle(idle.Time - 2.32, 16, 21, 4.2);
        double bend = Math.Tan((1.8 * Math.Sin(time * 2.25) + wobble) * Math.PI / 180);
        // The exposed tip bends farther than the pinned root at the crown.
        cowlickPose.Matrix = new Matrix(1, 0, -bend, 1, bend * 211, 0);

        double opacity = faceWeight * QuestionOpacity(elapsed);
        question.Opacity = opacity;
        puzzled.Opacity = opacity;
        questionOffset.Y = 39 - 24 * Math.Min(1, Math.Max(0, elapsed) / .35);
    }

    private void AnimateEyes(Point? pointer, double delta, double tailLook, Point tailTip, Point? pendantTarget, double surprise, double dizzy, double smile)
    {
        Vector pointerOffset = pointer is Point position ? position - new Point(ArtWidth / 2, 116) : default;
        var target = new Vector(Math.Clamp(pointerOffset.X / 18, -5, 5), Math.Clamp(pointerOffset.Y / 24, -3, 3));
        gaze += (target - gaze) * (1 - Math.Exp(-14 * delta));
        if (tailLook == 0) tailFocus = null;
        else if (tailFocus is null)
        {
            Vector direction = Reverse(tailTip, rig.Head.World.Matrix) - new Point(525, 510);
            direction.Normalize();
            tailFocus = new Vector(13.2 * direction.X, 9.7 * direction.Y);
        }
        Vector look = gaze + ((tailFocus ?? gaze) - gaze) * tailLook;
        double side = idle.Side;
        if (side != 0)
        {
            double height = idle.Action switch
            {
                IdleAction.Wings => 6.6,
                IdleAction.Breeze => 1.8,
                _ => -3
            };
            look += (new Vector(12 * Math.Sign(side), height) - look) * Math.Abs(side);
        }
        if (pendantTarget is Point focus && surprise > 0)
        {
            var head = rig.Head.World.Matrix;
            head.Append(bodyPose.Matrix);
            head.Append(drawing.Transform.Value);
            Vector direction = Reverse(focus, head) - new Point(525, 509);
            if (direction.Length > 1) direction.Normalize();
            look += (new Vector(13.2 * direction.X, 10.5 * direction.Y) - look) * surprise;
        }
        eyeArtwork.Look(look);

        if (idle.Action == IdleAction.None && smile == 0 && dragFace != DragFace.Dizzy && dragFace != DragFace.Rebound && dizzy == 0 && time >= nextBlink && PendantAvailable && !reactions.IsOccupied(PetParts.Face, time))
        {
            blinkStart = time;
            nextBlink = time + 2.5 + Random.Shared.NextDouble() * 4;
        }
        double elapsed = time - blinkStart;
        double blink = PendantAvailable ? Math.Max(idle.Closed, BlinkProgress(elapsed)) : 0;
        openingEyes.Opacity = eyeArtwork.Blink.Show(blink, (1 - dizzy) * (1 - smile) * (1 - eyeArtwork.Squeezed.Opacity));
    }

    internal static double WingBeat(double elapsed) => elapsed switch
    {
        < 0 or >= 1.06 => 0,
        < .15 => WingStroke(elapsed / .15, 0, 1.18, .45),
        < .38 => WingStroke((elapsed - .15) / .23, 1.18, -1.55, 3.0),
        < .63 => WingStroke((elapsed - .38) / .25, -1.55, .48, 1.15),
        < .88 => WingStroke((elapsed - .63) / .25, .48, -.16, 1.55),
        _ => WingStroke((elapsed - .88) / .18, -.16, 0, .65)
    };

    internal static double QuestionOpacity(double elapsed)
    {
        if (elapsed < 0 || elapsed >= 2) return 0;
        if (elapsed < .23) return Smooth(elapsed / .23);
        if (elapsed <= 1.52) return 1;
        return 1 - Smooth((elapsed - 1.52) / .48);
    }

    internal static double BlinkProgress(double elapsed)
    {
        const double close = .082, closed = .105, open = .223;
        if (elapsed < 0 || elapsed >= open) return 0;
        if (elapsed < close) return Smooth(elapsed / close);
        if (elapsed < closed) return 1;
        return 1 - Smooth((elapsed - closed) / (open - closed));
    }

    private static double Smooth(double value) => value * value * (3 - 2 * value);

    internal static (double Shadow, double Eyes, double Blush, double Smirk, double Wings) SampleAttack(double elapsed)
    {
        const double recovery = ReactionTimeline.HornFaceRecovery;
        const double fadeDuration = ReactionTimeline.HornDuration - recovery;
        return (LayerAmount(elapsed, 0, .23, recovery, ReactionTimeline.HornDuration),
            LayerAmount(elapsed, .05, .27, recovery, recovery + .77 * fadeDuration),
            LayerAmount(elapsed, 0, .13, recovery + .20 * fadeDuration, ReactionTimeline.HornDuration),
            LayerAmount(elapsed, .02, .23, recovery, recovery + .87 * fadeDuration),
            WingSpread(AttackWingTime(elapsed, 0)));
    }

    private static double AttackWingTime(double elapsed, double alongWing)
    {
        // Each rib stops at the end of the last lift. Folding starts after the wingtip has held too.
        double stroke = Math.Min(elapsed - ReactionTimeline.HornWingTipDelay * alongWing, ReactionTimeline.HornWingStrokeEnd);
        return stroke + Math.Max(0, elapsed - ReactionTimeline.HornWingFoldStart);
    }

    private static double WingSpread(double elapsed) =>
        LayerAmount(elapsed, .08, .66, ReactionTimeline.HornWingStrokeEnd,
            ReactionTimeline.HornWingStrokeEnd + ReactionTimeline.HornWingFold);

    internal static double AttackWingBeat(double elapsed) => elapsed switch
    {
        < 0 or >= ReactionTimeline.HornWingStrokeEnd + AttackWingFoldEase => 0,
        < .18 => WingStroke(elapsed / .18, 0, 1.31, .5),
        < .46 => WingStroke((elapsed - .18) / .28, 1.31, -1.62, 3.4),
        < .66 => WingStroke((elapsed - .46) / .20, -1.62, 0, 1.45),
        < .83 => WingStroke((elapsed - .66) / .17, 0, .74, .75),
        < 1.03 => WingStroke((elapsed - .83) / .20, .74, -.90, 2.9),
        < 1.21 => WingStroke((elapsed - 1.03) / .18, -.90, .78, .9),
        < 1.43 => WingStroke((elapsed - 1.21) / .22, .78, -.85, 2.8),
        < 1.62 => WingStroke((elapsed - 1.43) / .19, -.85, .65, .9),
        < ReactionTimeline.HornWingThirdStrokeEnd => WingStroke((elapsed - 1.62) / .24, .65, AttackWingDownPose, 2.6),
        < ReactionTimeline.HornWingStrokeEnd => WingStroke(
            (elapsed - ReactionTimeline.HornWingThirdStrokeEnd) /
            (ReactionTimeline.HornWingStrokeEnd - ReactionTimeline.HornWingThirdStrokeEnd), AttackWingDownPose, AttackWingHoldPose, .95),
        _ => WingStroke((elapsed - ReactionTimeline.HornWingStrokeEnd) / AttackWingFoldEase, AttackWingHoldPose, 0, 1.7)
    };

    private static double WingStroke(double phase, double from, double to, double drag)
    {
        // Speed rises with the initial drive, then drag grows with the stroke's travel.
        // A downstroke exposes more membrane and loses speed earlier than the lift.
        double driven = Smooth(Math.Clamp(phase, 0, 1));
        double travel = Math.Log(1 + drag * driven) / Math.Log(1 + drag);
        return from + (to - from) * travel;
    }

    private static double LayerAmount(double elapsed, double begin, double full, double release, double end) =>
        Smooth(Math.Clamp((elapsed - begin) / (full - begin), 0, 1)) *
        (1 - Smooth(Math.Clamp((elapsed - release) / (end - release), 0, 1)));

    private void GrowWingSpurs(double spread, double beat)
    {
        wingSpurs.Opacity = spread;
        leftSpurPose.Matrix = SpurMatrix(329, 1);
        rightSpurPose.Matrix = SpurMatrix(SpriteWidth - 329, -1);

        Matrix SpurMatrix(double root, double direction)
        {
            var matrix = Matrix.Identity;
            matrix.ScaleAt(.46 + 1.7 * spread, .56 + .63 * spread, root, 717);
            matrix.RotateAt(23 * beat * direction, root, 717);
            return matrix;
        }
    }

    private static DrawingGroup MakeWingSpurs(bool mirrored, Transform pose)
    {
        var ink = new Pen(Color("#15122B"), 9) { LineJoin = PenLineJoin.Round };
        return new DrawingGroup
        {
            Transform = pose,
            Children =
            {
                new GeometryDrawing(Color("#8166AD"), ink, mirrored ? RightWingSpur : WingSpur),
                new GeometryDrawing(Color("#D9C0FB"), null, mirrored ? Mirrored(WingSpurLight) : WingSpurLight)
            }
        };
    }

    public Reaction Region(Point point)
    {
        Point source = new((point.X - ArtworkInset.X) / SpriteScale, (point.Y - ArtworkInset.Y) / SpriteScale);
        source = Reverse(source, bodyPose.Matrix);
        Point head = Reverse(source, rig.Head.World.Matrix);
        Point torso = Reverse(source, rig.Torso.World.Matrix);
        Point tuft = Reverse(head, cowlickPose.Matrix);
        if (Opaque(tuft) && CowlickMask.FillContains(tuft)) return Reaction.Cowlick;
        if (PendantAvailable && pendant.Hit(head)) return Reaction.Brooch;
        var horn = RigArtwork.Get("horn-left");
        if (horn.Hit(Reverse(head, rig.LeftHorn.Local.Matrix)) ||
            horn.Hit(Reverse(Reverse(head, rig.RightHorn.Local.Matrix), RightHornPlacement))) return Reaction.Horn;
        if (fringe.Hit(head, Sprite)) return Reaction.Head;
        if (RigArtwork.Get("head").Hit(head)) return Reaction.Head;
        var ear = RigArtwork.Get("ear-right");
        if (LeftEarExposure.FillContains(head) && ear.Hit(LeftEarReflection.Transform(Reverse(head, leftEarPose.Matrix))))
            return Reaction.LeftEar;
        if (ear.Hit(Reverse(head, rightEarPose.Matrix))) return Reaction.RightEar;
        if (rightArmRig.HitHand(source)) return Reaction.Wave;
        if (leftShoulder.Hit(head, Sprite) || rightShoulder.Hit(head, Sprite) || bodySkin.Hit(source) || rightArmRig.Hit(source)) return Reaction.Body;
        if (leftWing.Hit(torso) || rightWing.Hit(torso)) return Reaction.Wing;
        if (wingSpurs.Opacity > .15 && (WingSpur.FillContains(Reverse(torso, leftSpurPose.Matrix)) ||
            RightWingSpur.FillContains(Reverse(torso, rightSpurPose.Matrix)))) return Reaction.Wing;
        if (HairArtwork.HitsBack(head)) return head.Y < 641 ? Reaction.Head : Reaction.Body;
        return tail.Hit(Reverse(source, rig.TailRoot.World.Matrix)) ? Reaction.Tail : Reaction.None;
    }

    protected override HitTestResult? HitTestCore(PointHitTestParameters args) =>
        Region(args.HitPoint) == Reaction.None ? null : new PointHitTestResult(this, args.HitPoint);

    protected override void OnRender(DrawingContext dc) => dc.DrawDrawing(drawing);

    private void AddExpressions(DrawingGroup pose)
    {
        var face = RigArtwork.Get("head");
        attackShadow.OpacityMask = new ImageBrush(face.Image);
        var shadow = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 352), EndPoint = new Point(0, 579),
            GradientStops = new GradientStopCollection
            {
                new(Color("#B63B2457").Color, 0),
                new(Color("#A23B2457").Color, .51),
                new(Color("#733B2457").Color, .75),
                new(Color("#003B2457").Color, 1)
            }
        };
        attackShadow.Children.Add(new GeometryDrawing(shadow, null, new RectangleGeometry(face.Bounds)));
        pose.Children.Add(attackShadow);

        glower.Children.Add(new GeometryDrawing(null, RoundPen("#54314E", 4.5), GlowerBrows));
        glower.Children.Add(new GeometryDrawing(null, RoundPen("#493043", 3.8),
            Shape("M 512,584 Q 526,587 540,583")));
        pose.Children.Add(glower);
    }

    private static Pen RoundPen(string color, double width) =>
        new(Color(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

    private void MakeQuestion()
    {
        var gradient = new LinearGradientBrush(System.Windows.Media.Color.FromRgb(246, 229, 255),
            System.Windows.Media.Color.FromRgb(187, 142, 239), 85);
        var font = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.ExtraBold, FontStretches.Normal);
        var glyph = new FormattedText("?", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, font, 147, gradient, 1);
        var glyphGeometry = glyph.BuildGeometry(new Point(847, 67));
        question.Transform = new TransformGroup { Children =
            { new RotateTransform(17, 891, 149), questionOffset } };
        question.Children.Add(new GeometryDrawing(gradient, new Pen(Color("#A077C9"), 2.6), glyphGeometry));
    }

    private static bool Hits(Geometry mask, MatrixTransform transform, Point point)
    {
        Point original = Reverse(point, transform.Matrix);
        return Opaque(original) && mask.FillContains(original);
    }

    private static Point Reverse(Point point, Matrix matrix)
    {
        matrix.Invert();
        return matrix.Transform(point);
    }

    private static bool Opaque(Point point) =>
        SpriteRect.Contains(point) && Sprite.IsOpaque((int)point.X, (int)point.Y);

    private static DrawingGroup Layer(Geometry? mask, Transform? transform = null)
    {
        var layer = new DrawingGroup { Children = { new ImageDrawing(Sprite.Image, SpriteRect) } };
        if (mask is not null) layer.ClipGeometry = mask;
        if (transform is not null) layer.Transform = transform;
        return layer;
    }

    private static Geometry Mirrored(Geometry path)
    {
        var reflected = path.CloneCurrentValue();
        reflected.Transform = new ScaleTransform(-1, 1, SpriteWidth / 2.0, 0);
        reflected.Freeze();
        return reflected;
    }

    private static Geometry Union(params Geometry[] shapes)
    {
        // Combine explicitly so an overlap remains filled even if a mirrored contour winds in reverse.
        Geometry? combined = null;
        foreach (Geometry part in shapes)
            combined = combined is null ? part : Combine(GeometryCombineMode.Union, combined, part);
        return combined ?? Geometry.Empty;
    }

    private static Geometry Combine(GeometryCombineMode mode, Geometry first, Geometry second)
    {
        var geometry = new CombinedGeometry(mode, first, second);
        geometry.Freeze();
        return geometry;
    }

    private static DrawingGroup MakeEar(Geometry shape, Transform pose, bool right)
    {
        var edge = right ? Shape("M 750,507 C 775,509 800,517 816,525 Q 825,532 816,539 C 803,549 777,559 754,565") :
            Shape("M 274,511 C 253,515 232,523 225,534 Q 225,538 229,541 Q 250,555 280,561");
        var interior = Combine(GeometryCombineMode.Exclude, shape, shape.GetWidenedPathGeometry(new Pen(Brushes.Black, 9)));
        if (right) interior = Combine(GeometryCombineMode.Exclude, interior, TasselMask);
        return new DrawingGroup
        {
            Transform = pose,
            Children =
            {
                new GeometryDrawing(Color("#F9E9E5"), null, shape),
                Layer(interior),
                new GeometryDrawing(null, RoundPen("#231A36", 5.5), edge)
            }
        };
    }

    private static Geometry Shape(string path)
    {
        Geometry geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }

    public static SolidColorBrush Color(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    private sealed class Wing
    {
        private static readonly double[] Ribs = [477, 422, 366, 312, 242, 165, 76];
        private const double RootHeight = 717;
        private readonly SpriteMesh mesh;
        private readonly bool mirrored;
        private readonly Rect bounds;
        private readonly DrawingGroup layer = new();

        public Wing(RigArtwork.Plate plate, BitmapSource shade, bool mirrored)
        {
            this.mirrored = mirrored;
            bounds = plate.Bounds;
            var source = new SpriteMesh.Section[Ribs.Length];
            for (int i = 0; i < Ribs.Length; i++)
                source[i] = new(new Point(Ribs[i], bounds.Top), new Point(Ribs[i], bounds.Bottom));
            mesh = new SpriteMesh(plate.Image, shade, bounds, new RectangleGeometry(bounds), source,
                seamOverlap: 3, partHit: plate.Hit);
            if (mirrored) layer.Transform = new MatrixTransform(-1, 0, 0, 1, SpriteWidth, 0);
            layer.Children.Add(mesh.Drawing);
        }

        public void AddTo(DrawingGroup pose) => pose.Children.Add(layer);

        public void Move(double flutter, double elapsed, double hornElapsed, IdlePose idle)
        {
            double practice = idle.WingTime(mirrored);
            double Stroke(double lag)
            {
                double manual = WingBeat(elapsed - lag);
                if (!double.IsFinite(practice)) return manual;
                double t = practice - lag;
                // Two small beats, each with a quicker lift and a softer return. No horn spread.
                double pair = t switch
                {
                    < 0 or >= 1.24 => 0,
                    < .15 => WingStroke(t / .15, 0, .79, .45),
                    < .38 => WingStroke((t - .15) / .23, .79, -.91, 2.5),
                    < .65 => WingStroke((t - .38) / .27, -.91, .88, .65),
                    < .89 => WingStroke((t - .65) / .24, .88, -.82, 2.5),
                    _ => WingStroke((t - .89) / .35, -.82, 0, 1.1)
                };
                return Math.Clamp(manual + pair * idle.Weight, -1.55, 1.18);
            }
            double x = Ribs[0];
            double drop = 0;
            double midWingTime = AttackWingTime(hornElapsed, .5);
            double dusk = .14 * Math.Max(0, -Stroke(.04) - AttackWingBeat(midWingTime)) +
                .14 * WingSpread(midWingTime);
            var sway = Matrix.Identity;
            sway.RotateAt(flutter, Ribs[0], RootHeight);
            for (int i = 0; i < Ribs.Length; i++)
            {
                // The two proximal segments stay in the torso. Only the outer chain unfolds.
                double offset = Math.Max(0, (double)(i - 2) / (Ribs.Length - 3));
                double bend = i < 2 ? 0 : i == 2 ? .28 : 1;
                double attackElapsed = AttackWingTime(hornElapsed, offset);
                double beat = Stroke(.08 * offset) + AttackWingBeat(attackElapsed);
                double spread = WingSpread(attackElapsed);
                if (i > 0)
                {
                    double segment = Ribs[i - 1] - Ribs[i];
                    double wingAngle = beat * (.28 + .27 * offset) * bend;
                    double length = segment * (1 + (AttackWingLength - 1) * spread * bend);
                    x -= length * Math.Cos(wingAngle);
                    drop -= length * Math.Sin(wingAngle) + segment * spread * (.19 + .36 * offset) * bend;
                }
                double foreshortened = 1 + (.31 * spread - .17 * Math.Abs(beat)) * offset;
                double twist = -(24 * beat + 24 * spread) * offset;
                var top = new Point(x + twist * .35, RootHeight + (bounds.Top - RootHeight) * foreshortened + drop - 33 * spread * offset);
                var edge = new Point(x - twist, RootHeight + (bounds.Bottom - RootHeight) * foreshortened + drop);
                mesh.SetSection(i, sway.Transform(top), sway.Transform(edge));
                if (i < Ribs.Length - 1) mesh.SetShadow(i, dusk);
            }
            mesh.Update();
        }

        public bool Hit(Point point) => mesh.Hit(mirrored ? new Point(SpriteWidth - point.X, point.Y) : point, Sprite);
    }
}
