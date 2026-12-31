using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 图标：24×24 的矢量路径，用到多大就按多大的像素画一张，任何缩放下都不糊
public static class Ico
{
    static readonly Dictionary<(string, int), Texture2D> _t = []; static readonly Dictionary<string, string> P = new()
    {
        ["inf"] = "<path d='M6.2 5.4 17.8 4l-1 12.6H7.4z'/><path d='M5 17.4h14.4l1.2 2.4H5z'/><path d='M11 .8h2.4v3.6H11z'/>",
        ["cav"] = "<path d='M8 22c.4-5.200-2.600-6.800-3.800-9.600L3 9.400 9 4.200 9.800 1.400l2.400 2.200c5.800 1 9 6.800 8.600 18.400h-6.400c.2-4.600-1-7-3.800-7.600L7.400 15.600l-2-1.400'/>",
        ["art"] = "<path d='m2.500 8.500 15-5 1.800 4.200-9 4.300z'/><path fill-rule='evenodd' d='M9 9.500a6 6 0 1 1 0 12 6 6 0 0 1 0-12m0 2.200a3.800 3.800 0 1 0 0 7.600 3.800 3.800 0 0 0 0-7.600'/><path d='m12 16.500 10 4.300-.8 1.700-9.800-3.600z'/>",
        ["gen"] = "<path d='M1.500 15.500C3.500 5 20.500 5 22.500 15.500c-6-3-15-3-21 0z'/><path d='M6 17.200h12v2.600H6z'/><path d='M11 3h2v5h-2z'/>",
        ["pike"] = "<path d='M4.500 1 6 5.500V23H3.800V5.500zM11.800 1l1.500 4.500V23h-2.200V5.500zM19.200 1l1.500 4.500V23h-2.200V5.500z'/>",
        ["sword"] = "<path d='M20.500 2.500 22 4 12.500 14.500l-1.800-1.800z'/><path d='m9 11.500 5 5-1.300 1.300-1.900-1.900-2.600 2.600-1.600-1.600L9.200 14.300 7.700 12.800z'/><path fill-rule='evenodd' d='M7 2.500a5 5 0 1 1 0 10 5 5 0 0 1 0-10m0 1.900a3.100 3.100 0 1 0 0 6.200 3.100 3.100 0 0 0 0-6.200'/>",
        ["bow"] = "<path fill-rule='evenodd' d='M6 2c9 1.500 13 8 13 10S15 20.500 6 22l.6-2C13 18 16.500 14 16.500 12S13 6 6.600 4z'/><path d='M6 2h1.200v20H6zM2 11.200h15v1.600H2z'/><path d='m17 9 5.500 3-5.500 3z'/>",
        ["spear"] = "<path d='M12.600 1l1.800 5V23h-2.200V6z'/><path fill-rule='evenodd' d='M7 7.500a5.500 5.500 0 1 1 0 11 5.500 5.500 0 0 1 0-11m0 2a3.500 3.500 0 1 0 0 7 3.500 3.500 0 0 0 0-7'/><path d='M18.200 1 20 6V23h-2.200V6z'/>",
        ["axe"] = "<path d='M10.500 2h2.400v21h-2.400z'/><path d='M12.900 3.200c4-1.600 6.600-.8 8.100 2.300-.6 3.400-2.900 6-6.300 6.500.4-1.900-.2-3-1.800-3.200z'/>",
        ["hbow"] = "<path d='M7 22c.4-4.400-2.200-5.800-3.200-8.200L2.600 11.200 7.700 6.700 8.400 4.300l2 1.900c5 .9 7.700 5.800 7.400 15.800h-5.500c.2-4-.9-6-3.300-6.500L6.500 16.500l-1.700-1.200'/><path fill-rule='evenodd' d='M15.500 1c4 .8 6.300 3.500 6.500 6s-1.300 4-3 5l-.3-1.600c1-.7 1.600-1.900 1.500-3.200-.2-1.800-1.900-3.700-4.500-4.600z'/>",
        ["mg"] = "<path d='M1.500 9h13v1.500h-13zM1.500 11.500h13V13h-13zM1.500 14h13v1.500h-13z'/><path fill-rule='evenodd' d='M15 6.500a6.500 6.500 0 1 1 0 13 6.500 6.500 0 0 1 0-13m0 2.300a4.200 4.200 0 1 0 0 8.400 4.200 4.200 0 0 0 0-8.400'/>",
        ["o_line"] = "<path d='M2 8h20v3H2zM2 13h20v3H2z'/>",
        ["o_column"] = "<path d='M8 2h8v3H8zM8 7h8v3H8zM8 12h8v3H8zM8 17h8v3H8z'/>",
        ["o_square"] = "<path fill-rule='evenodd' d='M4 4h16v16H4zm3.500 3.500v9h9v-9z'/>",
        ["o_run"] = "<path d='m3 5 8 7-8 7zM12 5l8 7-8 7z'/>",
        ["o_halt"] = "<path d='M5 5h14v14H5z'/>",
        ["o_will"] = "<path d='M2 11h11v2.500H2z'/><path d='m14 12.200 8-4.700-3.600 4.700 3.600 4.700z'/>",
        ["o_volley"] = "<path d='M2 5h10v2.200H2zM2 11h10v2.200H2zM2 17h10v2.200H2z'/><path d='m14 6 7-3-3 3 3 3zM14 12l7-3-3 3 3 3zM14 18l7-3-3 3 3 3z'/>",
        ["o_charge"] = "<path d='M3 21 17 7l-1.500-1.500L22 2l-3.500 6.500L17 7l1.300 1.300L5 22z'/><path d='m12 8 5 5-1.400 1.400-5-5z'/>",
        ["o_garrison"] = "<path d='m12 3 10 8h-3v10h-5v-6h-4v6H5V11H2z'/>",
        ["o_bomb"] = "<path fill-rule='evenodd' d='M12 6a8 8 0 1 1 0 16 8 8 0 0 1 0-16m0 2.200a5.800 5.800 0 1 0 0 11.600 5.800 5.800 0 0 0 0-11.600'/><path d='M11 1h2v8h-2zM11 19h2v4h-2zM1 13h6v2H1zM17 13h6v2h-6z'/><circle cx='12' cy='14' r='2'/>",
        ["w_rif"] = "<path d='M3 13.500C3 7.500 7 4 12 4s9 3.500 9 9.500l1.500 2H1.500z'/><path d='M5 17h14v2.200H5z'/>",
        ["w_lmg"] = "<path d='M1 9.500h13V7h3.500v2.500H23v4h-4.500L17 18h-2.600l1-4.500H9L6.500 19H4.300L6 13.500H1z'/><path fill-rule='evenodd' d='M10.500 3a3 3 0 1 1 0 6 3 3 0 0 1 0-6m0 1.600a1.400 1.400 0 1 0 0 2.800 1.400 1.400 0 0 0 0-2.800'/>",
        ["w_fpv"] = "<g fill='none' stroke='#fff' stroke-width='2'><circle cx='5' cy='5' r='3.6'/><circle cx='19' cy='5' r='3.6'/><circle cx='5' cy='19' r='3.6'/><circle cx='19' cy='19' r='3.6'/><path d='M5 5l14 14M5 19L19 5'/></g><rect x='9' y='8' width='6' height='8' rx='1.5'/>",
        ["w_sto"] = "<path d='M9 1.500h6v5H9zM10.800 6.500h2.400V17h-2.400z'/><path d='M9.500 17h5v5.500h-5z'/><path d='m3 5 3 2-3 2zM21 5l-3 2 3 2z'/>",
        ["w_snp"] = "<path fill-rule='evenodd' d='M12 3.500a8.500 8.500 0 1 1 0 17 8.500 8.500 0 0 1 0-17m0 2a6.500 6.500 0 1 0 0 13 6.500 6.500 0 0 0 0-13'/><path d='M11.200 1h1.600v8h-1.600zM11.200 15h1.600v8h-1.600zM1 11.200h8v1.600H1zM15 11.200h8v1.600h-8z'/>",
        ["w_flm"] = "<path d='M12.500 1.500c1 4-4.500 6.500-4.500 11 0 1.500.7 2.600 1.500 3.300-.3-2.600 1.500-4.300 2.800-5.600.3 2.700 2.700 3.600 2.700 6.300 0 1.700-.8 2.900-1.900 3.600 3.300-.4 5.900-2.900 5.900-6.700 0-5.200-5-7-6.500-11.900M8.300 16.300C6.500 15.500 5.500 14 5.300 12 3.600 16.500 6 20.700 10.500 21c-1.400-1-2.200-2.600-2.200-4.700'/>",
        ["w_atr"] = "<path d='m1 14 17-7.500 1 2L6.500 15 5 18.500 2.500 19l.8-3.700z'/><path d='M17 11.500h6v2h-1V17h-1.500v-3.500H17z'/>",
        ["w_mg"] = "<path d='M3 6h12v5H3zM15 7.500h7.500v2H15zM.800 7h2.200v3H.800z'/><path d='m8 11 2.200 0L15.500 21h-2.300L9.600 14 6 21H3.700z'/>",
        ["w_mor"] = "<path d='m14.800 1.500 3.400 1.800L10 18.700l-3.400-1.800z'/><path d='M3 19h11v2.500H3zM14.500 9.500 20 19.500h-2.300l-4.300-8z'/>",
        ["w_gun"] = "<path d='m1.500 6.500 14-1.500.5 3.500-14.200.6z'/><path d='M13.500 3h2.500v10h-2.500z'/><path fill-rule='evenodd' d='M12 10a5.800 5.800 0 1 1 0 11.600A5.800 5.800 0 0 1 12 10m0 2a3.800 3.800 0 1 0 0 7.600 3.800 3.800 0 0 0 0-7.600'/><path d='m16 15.500 7 4-.9 1.800-7-3.300z'/>",
        ["w_how"] = "<path d='M2.500 2.800 5.300 1l10.500 8.800-2.700 3z'/><path fill-rule='evenodd' d='M12 10a5.800 5.800 0 1 1 0 11.600A5.800 5.800 0 0 1 12 10m0 2a3.800 3.800 0 1 0 0 7.600 3.800 3.800 0 0 0 0-7.600'/><path d='m16 15.500 7 4-.9 1.800-7-3.300z'/>",
        ["w_tnk"] = "<path fill-rule='evenodd' d='M1 13.500 7.500 6.500H21L23 9l-3.500 9.500H4zm3 .1 1.300 2.900h12.800l2.200-6.300-.6-1.200H8.500z'/><path d='M9 10h7.500v2.200h4v1.500h-4V15H9z'/>",
        ["w_ft"] = "<path d='M9 4.500h7V9H9zM16 5.800h6.500v1.600H16z'/><path d='M4.500 9h14l3.500 4-2 5.500a2 2 0 0 1-2 1.500H5.500a3 3 0 0 1-3-2.300L1.500 12z'/>",
        ["w_aa"] = "<path d='m7.600 8 4.900-7.600 1.500 1L9.900 8zM12.100 8 17 .4l1.500 1L14.400 8z'/><path d='M3 8h15l4 3.500V16H2v-4.500z'/><path d='M6.500 13.500a3.500 3.500 0 1 1 0 7 3.500 3.500 0 0 1 0-7M17.500 13.500a3.500 3.500 0 1 1 0 7 3.500 3.500 0 0 1 0-7'/>",
        ["w_car"] = "<path d='M8.500 3.500h7V8h-7zM15.500 5h6v1.500h-6z'/><path d='M3 8h15l4 3.500V16H2v-4.500z'/><path d='M6.500 13.500a3.500 3.500 0 1 1 0 7 3.500 3.500 0 0 1 0-7M17.500 13.500a3.500 3.500 0 1 1 0 7 3.500 3.500 0 0 1 0-7'/>",
        ["w_ftr"] = "<path d='M11 1.500h2l.7 4H22v4h-8.300l-.7 8.500h3.500V21h-9v-3H11l-.7-8.500H2v-4h8.300z'/>",
        ["w_bmb"] = "<path d='M11 1h2l.6 3H23v3.600h-9.300L13 15h4v2.500H7V15h4l-.7-7.400H1V4h9.400z'/><path d='M8.500 19h1.800v4H8.500zM13.700 19h1.800v4h-1.800z'/>",
        ["w_hq"] = "<path d='M4 9.500C4 6 8 4 12 4s8 2 8 5.500l-1.500 3h-13z'/><path d='M5 13.500h14c1 1 1.500 2 1.500 3-3-1.200-14-1.200-17 0 0-1 .5-2 1.500-3z'/><path d='M11 6h2v4h-2z'/>",
        ["o_peel"] = "<path d='M3 13h18v8H3zm2 2v4h5v-4zm7 0v4h7v-4z' fill-rule='evenodd'/><path d='m2.500 8 8-5.500 1 1.600L4 9.500zM12.500 2.500l9 5-1 1.700-8.500-4.800z'/>",
    ["o_floor"] = "<path d='M4 21V8l8-5.500L20 8v13zm2.200-2.200h11.600v-3.300H6.200zm0-5.400h11.600v-3.200H6.200z' fill-rule='evenodd'/><path d='m12 3.600 3.600 4H8.400z'/>",
        ["o_peel"] = "<path d='M3 13h18v8H3zm2 2v4h5v-4zm7 0v4h7v-4z' fill-rule='evenodd'/><path d='m2.500 8 8-5.500 1 1.600L4 9.500zM12.500 2.500l9 5-1 1.700-8.500-4.800z'/>",
        ["o_sauto"] = "<path d='M12 2 21 5v7c0 5-4 8.500-9 10-5-1.500-9-5-9-10V5z'/>",
        ["o_scr"] = "<circle cx='13' cy='5' r='2.600'/><path d='M9 8.500h5.500l2 4.500 4 1.500-.7 2-5.300-1.700-1.200-2-1 3h4.200l-1 6h-2.300l.4-3.700H8.500L5.500 21.500H3L7 13z'/>",
        ["o_spr"] = "<circle cx='20' cy='12.500' r='2.500'/><path d='M1.500 15.500 13 12.500h4.500v3.300L13 17.500H1.500z'/><path d='M13 8.500h10V10H13z'/>",
        ["o_sst"] = "<circle cx='12' cy='3.600' r='2.600'/><path d='M9 7h6l1.600 7.500-1.900.5L14 11.500V22h-1.700v-6h-.6v6H10V11.500L9.300 15l-1.900-.5z'/><path d='M17.800 4h1.400v18h-1.400z'/>",
        ["o_cap"] = "<path fill-rule='evenodd' d='M12 2a10 10 0 1 1 0 20 10 10 0 0 1 0-20m0 1.900a8.100 8.100 0 1 0 0 16.200 8.100 8.100 0 0 0 0-16.200'/><path d='M11.200 6h1.600l.4 3.200L18.500 11v1.800l-5.300-.3-.4 3 1.700 1.100v1.200L12 17.200l-2.500.6v-1.200l1.700-1.100-.4-3-5.300.3V11l5.300-1.800z'/>",
        ["w_hel"] = "<path d='M1 4h22v1.700H13v2.600h1.500c3 0 5 2.200 5 4.900 0 1.700-1.300 2.800-3 2.800H9.500c-1.700 0-2.900-1.200-3.200-2.800L6 11.500 2.500 10.800V7h1.600l.9 1.800 6 .200V5.700H1z'/><path d='M7 18.500h12v1.700H7zM9.500 16h1.500v3H9.500zM15 16h1.500v3H15z'/>",
        ["w_atk"] = "<path d='M1 4h22v1.700H13V8h2.500l5.500 3.200v2.300L16 15H9.500l-3-2.800L2.500 11V7.500h1.600L5 9.300l6 .200V5.700H1z'/><path d='M7 16.500h8.500V19H7zM17 14.500h5v1.400h-5z'/>",
        ["w_apc"] = "<path fill-rule='evenodd' d='M2 7.500 5 5h15l2.500 6L20 17.500H4.500L1.500 13zm3.500.6v3.200h3V8.100zm5 0v3.200h3V8.100zm5 0v3.200h3V8.100z'/><path d='M5 18.500h14v2H5zM11 2.500h7V4h-7z'/>",
        ["w_msl"] = "<path d='M2 15.500 14.500 6l5.500-1.500-2.800 5L4.500 19z'/><path d='m1 13 3.500-.5L2.500 15zM5.500 20l2.800-2 .5 3.500z'/><path d='M11 17.500h2l3 4.500h-2.200L12 19.400 10.300 22H8z'/>",
        ["w_sam"] = "<path d='M10.800 2 12 0l1.200 2v9h-2.400z'/><path d='m8.500 11.500 2.300-3V13zM15.500 11.500l-2.300-3V13zM4 15l14.500-4 .5 2-14.500 4z'/><path d='m8 17 3-1 2 6h-2.200z'/>",
        ["w_rl"] = "<path d='M1 9.500h22v3H1z'/><path d='M0 8.200h3v5.600H0zM9 12.500h2V15H9z'/><path d='m10 14 1.800 0L17 22h-2.300L11 16.500 7.500 22H5.200z'/>",
        ["o_ride"] = "<path d='M3 17h18v2.500H3zM5 9h14l2 7H3z'/><path d='M11 0h2v4h2.800L12 8 8.200 4H11z'/>",
        ["o_out"] = "<path d='M3 3h18l-2 7H5zM3 0h18v2H3z'/><path d='M11 11h2v7h3l-4 5-4-5h3z'/>",
        ["o_lift"] = "<path d='M1 3h22v1.800h-9.900V7H16c3 0 5 2 5 4.600 0 1.500-1.200 2.400-2.700 2.400H9.800c-1.800 0-2.900-1-3.100-2.500L2.500 10V6.500H4L5 8l6-.200V4.800H1z'/><path d='m8 15.500 0 3H5.800L9 23l3.200-4.500H10v-3zM14.200 22.500v-3H12l3.200-4.500 3.200 4.500h-2.200v3z'/>",
        ["o_home"] = "<path d='M12 2.500 22 11h-3v10h-5v-6h-4v6H5V11H2z'/>",
        ["jav"] = "<path d='M20.500 1.500 23 1l-.5 2.500L5 21l-1.600-1.600z'/><path fill-rule='evenodd' d='M7.500 3.500a5.300 5.300 0 1 1 0 10.600 5.300 5.300 0 0 1 0-10.600m0 2a3.300 3.300 0 1 0 0 6.600 3.300 3.300 0 0 0 0-6.600'/><path d='m12 22.500-1.500-1.500 9-9L21 13.500z'/>",
        ["leg"] = "<path fill-rule='evenodd' d='M4 3.500c3-1.200 7-1.200 10 0v15c-3 1.500-7 1.500-10 0zm2 1.500v12.200c2 .8 4 .8 6 0V5c-2-.6-4-.6-6 0'/><path d='M8 8.500h2v5H8zM18.200 1l1.300 5V23h-2.200V6z'/>",
        ["sling"] = "<path d='M20.600 1.500 22.500 3.200C19 8 15 12.500 10.500 15.500L9.200 14C13.500 10.500 17 6.500 20.600 1.500z'/><path d='M18 1.200 19.600 1.800C16.500 7 12.500 10 7 12.300L6.300 10.500C11.500 8.200 15 5.500 18 1.200z'/><path fill-rule='evenodd' d='M6.500 10a6 6 0 1 1 0 12 6 6 0 0 1 0-12m0 3a3 3 0 1 0 0 6 3 3 0 0 0 0-6'/>",
        ["ele"] = "<path d='M22.600 12.500c0-4.800-3.600-7.300-8.400-7.300-2.300 0-4 .5-5.500 1.300C6.500 5.600 3.800 6.900 3 9.600c-.6 2.100-.4 4-.6 6.100-.1 1.300-.5 2-1.600 2.100v1.900c2.500.2 3.600-1.300 3.700-3.700l.2-2.300c.6.6 1.400 1 2.300 1.200L6.900 21.500h3.700l.6-4.200c1.900.4 3.900.4 5.700 0l.7 4.200h3.500l-.2-5c.5-.6 1-1.300 1.200-2.100l.7 3.300 1-.3z'/><path d='M4.800 14.600 1.200 13.300l-.3 1.100 3.600 1.700z'/>",
        ["chariot"] = "<path fill-rule='evenodd' d='M15.500 9.500a6.200 6.200 0 1 1 0 12.400 6.200 6.200 0 0 1 0-12.400m0 1.700a4.500 4.500 0 1 0 0 9 4.500 4.500 0 0 0 0-9'/><path d='M14.900 11h1.200v9.400h-1.200zM10.800 15.100h9.400v1.200h-9.400z'/><path d='M11.200 5.200 21 3.600l1.400 6.300-1.500.6C19.400 8.700 17.600 8 15.500 8c-2.300 0-4.200.9-5.600 2.500L1 8.900l.3-1.600 9.200 1.300z'/>",
        ["pause"] = "<path d='M6 4h4v16H6zM14 4h4v16h-4z'/>", ["play"] = "<path d='M6 3.500 20 12 6 20.500z'/>", ["gear"] = "<path d='M3 6h9v2H3zM16 6h5v2h-5zM13 4h2v6h-2zM3 16h4v2H3zM11 16h10v2H11zM8 14h2v6H8z'/>",
        ["down"] = "<path d='M4.600 8 12 15.200 19.400 8l1.600 1.700-9 8.800-9-8.800z'/>", ["x"] = "<path d='M5.500 4 12 10.500 18.500 4 20 5.500 13.500 12 20 18.500 18.500 20 12 13.500 5.500 20 4 18.500 10.500 12 4 5.500z'/>", ["search"] = "<path fill-rule='evenodd' d='M10 2.500a7.500 7.500 0 1 1 0 15 7.500 7.500 0 0 1 0-15m0 2.200a5.300 5.300 0 1 0 0 10.600 5.300 5.300 0 0 0 0-10.600'/><path d='m15.200 16.800 1.600-1.600 5.200 5.200-1.600 1.600z'/>",
        ["dice"] = "<path fill-rule='evenodd' d='M3 3h18v18H3zm2.200 2.200v13.600h13.600V5.200z'/><circle cx='8.500' cy='8.500' r='1.700'/><circle cx='15.500' cy='8.500' r='1.700'/><circle cx='12' cy='12' r='1.700'/><circle cx='8.500' cy='15.500' r='1.700'/><circle cx='15.500' cy='15.500' r='1.700'/>", ["flag"] = "<path d='M4 2h2v20H4zM7 3h13l-3.500 4.500L20 12H7z'/>",
        ["s_rout"] = "<path d='M5 2h2v20H5zM8 3h12v9H8z'/>", ["s_pin"] = "<path d='M10.500 2h3v10.500h5L12 20 5.500 12.500h5zM4 21h16v2H4z'/>", ["s_ammo"] = "<path fill-rule='evenodd' d='M12 1.500c2 2 3 4.500 3 7V22H9V8.500c0-2.500 1-5 3-7M11 11v9h2v-9z'/><path d='M2 3.500 3.500 2 22 20.500 20.500 22z'/>", ["s_melee"] = "<path d='M3 2h3l12 13 2-1 1 1.500-2.500 2 3 3L20 22l-3-3-2.500 2.500-1.500-1.500 1.500-2zM21 2h-3L6 15l-2-1-1 1.500 2.500 2-3 3L4 22l3-3 2.500 2.500L11 20l-1.500-2z'/>", ["s_tired"] = "<path fill-rule='evenodd' d='M8 1.500h8v2.800h3V22H5V4.300h3zM7.200 6.500V15h9.600V6.500z'/>", ["s_low"] = "<path d='M12 2 22.500 21h-21zM11 9v6h2V9zm0 7.500v2h2v-2z' fill-rule='evenodd'/>",
        ["person"] = "<circle cx='12' cy='7' r='4.500'/><path d='M3.500 21c0-5 3.800-8 8.500-8s8.500 3 8.500 8z'/>", ["chip"] = "<path fill-rule='evenodd' d='M5 5h14v14H5zm3 3v8h8V8z'/><path d='M8 1.500h2V4H8zM14 1.500h2V4h-2zM8 20h2v2.500H8zM14 20h2v2.500h-2zM1.500 8H4v2H1.500zM1.500 14H4v2H1.500zM20 8h2.500v2H20zM20 14h2.500v2H20z'/>",
    };

    static Ico()
    {
        P["o_call"] = P["w_ftr"]; P["scythe"] = P["chariot"] + "<path d='M20.800 14.300c2.200.5 3 2.100 2.900 4.600-.9-1.600-1.800-2.300-3.200-2.500z'/>"; int i = P["hbow"].IndexOf("<path fill-rule", System.StringComparison.Ordinal); P["hjav"] = P["hbow"][..i] + "<path d='M22.500 1.500 21.800 4.600 11.500 13.200 10.500 12 20 3.200z'/>";
    }

    // size 是界面单位；实际像素按界面缩放算
    public static Texture2D Get(string name, int size = 20)
    {
        int px = Mathf.Max(8, Mathf.RoundToInt(size * Look.Scale)); if (_t.TryGetValue((name, px), out var t)) return t; if (!P.TryGetValue(name, out var p) && !Sea.SeaIco.P.TryGetValue(name, out p)) { GD.PushError("没有图标 " + name); p = P["x"]; }
        var im = new Image(); im.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='24' height='24' viewBox='0 0 24 24' fill='#fff'>{p}</svg>", px / 24f); t = ImageTexture.CreateFromImage(im); t.SetMeta("n", name); _t[(name, px)] = t; return t;
    }
    public static bool Has(string n) => P.ContainsKey(n) || Sea.SeaIco.P.ContainsKey(n);

    // 近现代士兵不举旗。选兵栏和战力条使用同一张小旗，不改变阵营色。
    static readonly Dictionary<string, Texture2D> _flags = [];
    public static Texture2D Flag(string nation)
    {
        nation = nation switch { "ya" => "ua", "yb" => "ub", "yr" => "ur", "yc" => "uc", _ => nation };
        if (nation is not ("ua" or "ub" or "ur" or "uc" or "yk" or "yp")) return null;
        if (_flags.TryGetValue(nation, out var t)) return t;
        const string star = "M0 -1 .225 -.309 .951 -.309 .363 .118 .588 .809 0 .382 -.588 .809 -.363 .118 -.951 -.309 -.225 -.309Z";
        static string Usa()
        {
            var b = new System.Text.StringBuilder("<rect width='30' height='20' fill='#b31942'/><g transform='scale(.01153846 .01538462)' fill='white'>");
            for (int i = 1; i < 13; i += 2) b.Append($"<rect y='{i * 100}' width='2600' height='100'/>");
            b.Append("<rect width='1040' height='700' fill='#273567'/>");
            for (int i = 0; i < 9; i++) for (int j = 1 + i % 2; j <= 11; j += 2)
                b.Append($"<path transform='translate({j * 87} {(i + 1) * 70}) scale(38 29)' d='{star}'/>");
            return b.Append("</g>").ToString();
        }
        string svg = nation switch
        {
            "ua" => Usa(),
            "yk" => "<rect width='30' height='10' fill='#0057b7'/><rect y='10' width='30' height='10' fill='#ffdd00'/>",
            "yp" => "<rect width='30' height='20' fill='white'/><rect width='30' height='6.67' fill='#239f40'/><rect y='13.33' width='30' height='6.67' fill='#da0000'/><path stroke='white' stroke-width='.65' stroke-dasharray='1 .4' d='M0 6H30M0 14H30'/><g fill='#da0000'><path d='M15 7.1L15.5 7.8V11.9L15 12.9L14.5 11.9V7.8Z'/><path d='M13.5 7.5Q10.6 10 13.4 12Q11.9 10 13.5 7.5M16.5 7.5Q19.4 10 16.6 12Q18.1 10 16.5 7.5'/><path d='M14 7.7Q12.4 11 15 12Q17.6 11 16 7.7Q18.8 11.1 15 12.6Q11.2 11.1 14 7.7'/></g>",
            "ub" => "<rect width='30' height='20' fill='#012169'/><path stroke='white' stroke-width='4' d='M0 0L30 20M0 20L30 0'/><path fill='#c8102e' d='M0 0L15 10H12.6L0 1.6ZM0 20L15 10H17.4L2.4 20ZM30 20L15 10H17.4L30 18.4ZM30 0L15 10H12.6L27.6 0Z'/><path stroke='white' stroke-width='6.6' d='M0 10H30M15 0V20'/><path stroke='#c8102e' stroke-width='4' d='M0 10H30M15 0V20'/>",
            "ur" => "<rect width='30' height='20' fill='white'/><rect y='6.667' width='30' height='6.667' fill='#0039a6'/><rect y='13.333' width='30' height='6.667' fill='#d52b1e'/>",
            _ => $"<rect width='30' height='20' fill='#de2910'/><g fill='#ffde00'><path transform='translate(5 5) scale(3)' d='{star}'/><path transform='translate(10 2) rotate(-121)' d='{star}'/><path transform='translate(12 4) rotate(-98)' d='{star}'/><path transform='translate(12 7) rotate(-74)' d='{star}'/><path transform='translate(10 9) rotate(-51)' d='{star}'/></g>"
        };
        using var im = new Image();
        var err = im.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='30' height='20' viewBox='0 0 30 20'>{svg}</svg>", 3);
        if (err != Error.Ok) throw new System.InvalidOperationException($"国旗图标 {nation} 加载失败，{err}");
        im.GenerateMipmaps();
        return _flags[nation] = ImageTexture.CreateFromImage(im);
    }

    // 兵种用哪个图标
    public static string Of(Kind K)
    {
        if (K.Modern) return Modern(K); if (K.Big != BigK.No) return K.Big == BigK.Elephant ? "ele" : K.Scy ? "scythe" : "chariot"; bool inf = K.Cls == Cls.Inf; if (K.Proj == "jav") return inf ? "jav" : "hjav"; if (K.Set == "leg") return "leg"; if (K.Mg) return "mg"; if (K.Cls == Cls.Cav && K.Range > 0 && K.Set != "hgn") return "hbow"; if (K.Set == "axe" && inf) return "axe";
        if (K.Proj is "stone" or "bola") return "sling"; if (inf && (K.Spear || K.Set == "spr")) return "spear"; if (K.Pike) return "pike"; if (K.Set == "swd" && inf) return "sword"; if (K.Proj != null) return "bow"; return K.Cls switch { Cls.Cav => "cav", Cls.Art => "art", Cls.Gen => "gen", _ => "inf" };
    }
    static string Modern(Kind K)
    {
        var db = GameDb.Get; if (K.Hel) return db.Air[K.Ac].Atk ? "w_atk" : "w_hel"; if (K.Cls == Cls.Gen) return "w_hq"; if (K.Cls == Cls.Air) { var a = db.Air[K.Ac]; return (a.W2 || a.Cw ? a.Bm : K.Label.Contains("轰炸") || K.Label.Contains("强击")) ? "w_bmb" : "w_ftr"; }
        if (K.Cls == Cls.Veh) { var v = db.Veh[K.Vh]; if (v.Cap > 0) return "w_apc"; if (v.Aa.ValueKind == System.Text.Json.JsonValueKind.Object) return "w_aa"; return K.Vh is "ft" or "ftm" ? "w_ft" : v.Whl || v.Ht ? "w_car" : "w_tnk"; }
        if (J.I(K.Raw, "fpv") > 0) return "w_fpv";
        if (K.Msl != null) return "w_msl"; if (K.Aam) return "w_sam"; if (K.Rl) return "w_rl"; if (K.Cls == Cls.Art) return K.Mg ? "w_mg" : K.Mo ? "w_mor" : K.Lob ? "w_how" : "w_gun"; if (K.Snp) return "w_snp"; if (K.FoeV) return "w_atr"; bool lmg = false; foreach (var a in K.Sq) { if (a == "flm") return "w_flm"; if (a == "vil" || db.Arm.TryGetValue(a, out var q) && q.T == "lmg") lmg = true; }
        return K.Sto ? "w_sto" : lmg ? "w_lmg" : "w_rif";
    }
}