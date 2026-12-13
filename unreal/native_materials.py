"""Native Unreal master materials for imported Valorant PBR material instances.

The original Valorant master graph/functions/static switches are not recoverable from the cooked material data. This
builds a stable, project-owned PBR master that uses the same parameter names as the glTF/Interchange material
instances (BaseColor, MetallicRoughness, Normal, Occlusion, Emissive), so reparenting preserves every source
override. Unused source parameters are kept on the master for inspection/round-tripping.

Run from import_manifest.py; it is a helper module, not a command.
"""
import unreal

ROOT = "/Game/ValorantPorting/Materials"

TEXTURES = [
    "BaseColorTexture", "MetallicRoughnessTexture", "NormalTexture", "OcclusionTexture",
    "SpecularTexture", "EmissiveTexture", "IridescenceTexture", "IridescenceThicknessTexture",
    "AnisotropyTexture",
]
SCALARS = [
    "BaseColorTexture_Rotation", "BaseColorTexture_TexCoord",
    "MetallicRoughnessTexture_Rotation", "MetallicRoughnessTexture_TexCoord",
    "MetallicFactor", "RoughnessFactor", "NormalTexture_Rotation", "NormalTexture_TexCoord",
    "NormalScale", "OcclusionTexture_Rotation", "OcclusionTexture_TexCoord", "OcclusionStrength",
    "IOR", "SpecularTexture_Rotation", "SpecularTexture_TexCoord", "SpecularFactor",
    "EmissiveTexture_Rotation", "EmissiveTexture_TexCoord", "EmissiveStrength", "AlphaCutoff",
    "IridescenceIOR", "IridescenceFactor", "IridescenceThicknessMinimum", "IridescenceThicknessMaximum",
    "IridescenceTexture_Rotation", "IridescenceTexture_TexCoord",
    "IridescenceThicknessTexture_Rotation", "IridescenceThicknessTexture_TexCoord",
    "AnisotropyStrength", "AnisotropyRotation", "AnisotropyTexture_Rotation", "AnisotropyTexture_TexCoord",
]
VECTORS = ["BaseColorFactor", "EmissiveFactor"]
for _texture in TEXTURES:
    VECTORS.append(_texture + "_OffsetScale")
    VECTORS.append(_texture + "_TilingMethod")

BLENDS = {
    "Opaque": ("M_VP_Opaque", "BLEND_OPAQUE"),
    "Masked": ("M_VP_Masked", "BLEND_MASKED"),
    "Translucent": ("M_VP_Translucent", "BLEND_TRANSLUCENT"),
    "Additive": ("M_VP_Additive", "BLEND_ADDITIVE"),
}

# The master must compile even before any instance overrides its textures. UE 5.8 rejects
# unassigned Normal/LinearColor texture parameters because the engine default is a Color
# texture, so seed them with real imported textures of the matching sampler type.
DEFAULT_NORMAL_TEXTURE = (
    "/Game/ValorantPorting/Skirmish_A/Materials/Textures/Ground_M0_StoneBricks_NM."
    "Ground_M0_StoneBricks_NM"
)
DEFAULT_MRA_TEXTURE = (
    "/Game/ValorantPorting/Skirmish_A/Materials/Textures/Ground_M0_StoneBricks_MRA."
    "Ground_M0_StoneBricks_MRA"
)


def blend_family(blend):
    """Map source blend-mode names to the four portable master families."""
    value = (blend or "").lower()
    if "additive" in value:
        return "Additive"
    if "masked" in value:
        return "Masked"
    if "translucent" in value or "transmittance" in value:
        return "Translucent"
    return "Opaque"


def _master_name(blend, two_sided):
    base, _ = BLENDS[blend]
    return base + ("_DS" if two_sided else "")


def _expr(material, expression_class, x, y, **values):
    expression = unreal.MaterialEditingLibrary.create_material_expression(material, expression_class, x, y)
    for name, value in values.items():
        try:
            expression.set_editor_property(name, value)
        except Exception as error:
            unreal.log_warning("VP_MATERIAL_EXPR_SET_FAILED " + expression_class.__name__ + " " + name + " " + str(error))
    return expression


def _texture(material, name, x, y, sampler):
    return _expr(material, unreal.MaterialExpressionTextureSampleParameter2D, x, y,
                 parameter_name=name, sampler_type=sampler)


def _scalar(material, name, value, x, y):
    return _expr(material, unreal.MaterialExpressionScalarParameter, x, y,
                 parameter_name=name, default_value=float(value))


def _vector(material, name, value, x, y):
    return _expr(material, unreal.MaterialExpressionVectorParameter, x, y,
                 parameter_name=name, default_value=unreal.LinearColor(*value))


def _connect(expression, output, target, input_name):
    try:
        return unreal.MaterialEditingLibrary.connect_material_expressions(expression, output, target, input_name)
    except Exception as error:
        unreal.log_warning("VP_MATERIAL_CONNECT_FAILED " + str(error))
        return False


def _property(expression, output, material_property):
    try:
        return unreal.MaterialEditingLibrary.connect_material_property(expression, output, material_property)
    except Exception as error:
        unreal.log_warning("VP_MATERIAL_PROPERTY_FAILED " + str(error))
        return False


def _multiply(material, a, a_output, b, b_output, x, y):
    node = _expr(material, unreal.MaterialExpressionMultiply, x, y)
    _connect(a, a_output, node, "A")
    _connect(b, b_output, node, "B")
    return node


def _blend_enum(name):
    return getattr(unreal.BlendMode, name)


def create_master(blend, two_sided=False, switch_names=None, extra_textures=None, extra_scalars=None,
                  extra_vectors=None):
    """Create/rebuild one master material for a blend family and return it."""
    extra_textures = sorted(set(extra_textures or []))
    extra_scalars = sorted(set(extra_scalars or []))
    extra_vectors = sorted(set(extra_vectors or []))
    material_name = _master_name(blend, two_sided)
    blend_enum = BLENDS[blend][1]
    path = ROOT + "/" + material_name
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        # Rebuild in place: deleting the asset would null the Parent of every imported instance that already points
        # at it (and clear their overrides) on a re-import.
        material = unreal.EditorAssetLibrary.load_asset(path)
        unreal.MaterialEditingLibrary.delete_all_material_expressions(material)
    else:
        factory = unreal.MaterialFactoryNew()
        material = unreal.AssetToolsHelpers.get_asset_tools().create_asset(material_name, ROOT, unreal.Material, factory)
    if material is None:
        unreal.log_warning("VP_MATERIAL_MASTER_FAILED " + material_name)
        return None
    material.set_editor_property("blend_mode", _blend_enum(blend_enum))
    material.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_DEFAULT_LIT)
    material.set_editor_property("two_sided", bool(two_sided))
    if blend == "Masked":
        try:
            material.set_editor_property("opacity_mask_clip_value", 0.333)
        except Exception:
            pass

    # Base color: texture RGB * factor.
    base = _texture(material, "BaseColorTexture", -700, -100, unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)
    base_factor = _vector(material, "BaseColorFactor", (1, 1, 1, 1), -700, 100)
    base_mul = _multiply(material, base, "RGB", base_factor, "", -350, 0)
    _property(base_mul, "", unreal.MaterialProperty.MP_BASE_COLOR)

    # Metallic (R), roughness (G) and occlusion (B) from the packed MRA texture.
    mra = _texture(material, "MetallicRoughnessTexture", -700, 300,
                   unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR)
    mra_default = unreal.EditorAssetLibrary.load_asset(DEFAULT_MRA_TEXTURE)
    if mra_default:
        mra.set_editor_property("texture", mra_default)
    metallic = _scalar(material, "MetallicFactor", 1.0, -700, 450)
    metallic_mul = _multiply(material, mra, "R", metallic, "", -350, 350)
    _property(metallic_mul, "", unreal.MaterialProperty.MP_METALLIC)

    roughness = _scalar(material, "RoughnessFactor", 1.0, -700, 550)
    roughness_mul = _multiply(material, mra, "G", roughness, "", -350, 500)
    _property(roughness_mul, "", unreal.MaterialProperty.MP_ROUGHNESS)

    occlusion = _scalar(material, "OcclusionStrength", 1.0, -700, 650)
    occlusion_mul = _multiply(material, mra, "B", occlusion, "", -350, 650)
    _property(occlusion_mul, "", unreal.MaterialProperty.MP_AMBIENT_OCCLUSION)

    normal = _texture(material, "NormalTexture", -700, 800, unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL)
    normal_default = unreal.EditorAssetLibrary.load_asset(DEFAULT_NORMAL_TEXTURE)
    if normal_default:
        normal.set_editor_property("texture", normal_default)
    _property(normal, "RGB", unreal.MaterialProperty.MP_NORMAL)

    # Emissive: texture RGB * factor * strength.
    emissive = _texture(material, "EmissiveTexture", -700, 1000, unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)
    emissive_factor = _vector(material, "EmissiveFactor", (1, 1, 1, 1), -700, 1150)
    emissive_mul = _multiply(material, emissive, "RGB", emissive_factor, "", -350, 1050)
    emissive_strength = _scalar(material, "EmissiveStrength", 1.0, -350, 1200)
    emissive_total = _multiply(material, emissive_mul, "", emissive_strength, "", -100, 1080)
    _property(emissive_total, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)

    if blend == "Masked":
        _property(base, "A", unreal.MaterialProperty.MP_OPACITY_MASK)
    elif blend in ("Translucent", "Additive"):
        _property(base, "A", unreal.MaterialProperty.MP_OPACITY)

    # Keep every source parameter on the master, even when the graph does not use it, so a reparented instance keeps
    # its overrides (specular/iridescence/anisotropy/texcoord rotation metadata). Unused expressions still appear in
    # the parameter list.
    used_textures = {"BaseColorTexture", "MetallicRoughnessTexture", "NormalTexture", "EmissiveTexture"}
    used_scalars = {"MetallicFactor", "RoughnessFactor", "OcclusionStrength", "EmissiveStrength"}
    used_vectors = {"BaseColorFactor", "EmissiveFactor"}
    y = 1400
    for name in TEXTURES:
        if name in used_textures:
            continue
        sampler = unreal.MaterialSamplerType.SAMPLERTYPE_COLOR
        _texture(material, name, -700, y, sampler)
        y += 180
    for name in SCALARS:
        if name in used_scalars:
            continue
        _scalar(material, name, 0.0, -400, y)
        y += 70
    for name in VECTORS:
        if name in used_vectors:
            continue
        _vector(material, name, (1, 1, 1, 1), -100, y)
        y += 90
    for name in extra_textures:
        _texture(material, name, -700, y, unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)
        y += 180
    for name in extra_scalars:
        _scalar(material, name, 0.0, -400, y)
        y += 70
    for name in extra_vectors:
        _vector(material, name, (1, 1, 1, 1), -100, y)
        y += 90
    for name in switch_names or []:
        _expr(material, unreal.MaterialExpressionStaticSwitchParameter, 100, y,
              parameter_name=name, default_value=False)
        y += 70

    # Cooking needs the material's usage flags; without them a cooked build can strip the shader.
    for usage_name in ("MATUSAGE_STATIC_MESH", "MATUSAGE_SKELETAL_MESH", "MATUSAGE_PARTICLE_SPRITES",
                       "MATUSAGE_SPLINE_MESH", "MATUSAGE_INSTANCED_STATIC_MESHES"):
        try:
            unreal.MaterialEditingLibrary.set_material_usage(material, getattr(unreal.MaterialUsage, usage_name))
        except Exception as error:
            unreal.log_warning("VP_MATERIAL_USAGE_FAILED " + material_name + " " + usage_name + " " + str(error))

    unreal.MaterialEditingLibrary.layout_material_expressions(material)
    errors = unreal.MaterialEditingLibrary.recompile_material(material)
    material.modify()
    saved = unreal.EditorAssetLibrary.save_asset(material.get_path_name(), only_if_is_dirty=False)
    unreal.log("VP_MATERIAL_MASTER " + material.get_path_name() + " blend=" + blend +
               " twoSided=" + str(bool(two_sided)) +
               " textures=" + str(len(TEXTURES)) + " scalars=" + str(len(SCALARS)) +
               " vectors=" + str(len(VECTORS)) + " switches=" + str(len(switch_names or [])) +
               " compile_errors=" + str(len(errors or [])) + " saved=" + str(saved))
    return material


def _blend_map(manifest):
    result = {}
    for part in manifest.get("Parts") or []:
        for material in part.get("Materials") or []:
            name = (material.get("MaterialName") or material.get("Name") or "").lower()
            blend = material.get("BlendMode") or "Opaque"
            if name:
                result[name] = blend
    return result


def _switch_values(manifest):
    result = {}
    for part in manifest.get("Parts") or []:
        for material in part.get("Materials") or []:
            name = (material.get("MaterialName") or material.get("Name") or "").lower()
            if not name:
                continue
            values = {}
            for switch in material.get("Switches") or []:
                key, _, raw = switch.partition("=")
                if key:
                    values[key] = raw.strip().lower() == "true"
            if values:
                result[name] = values
    return result


def _capture(instance):
    textures, scalars, vectors, switches = {}, {}, {}, {}
    try:
        for name in unreal.MaterialEditingLibrary.get_texture_parameter_names(instance):
            try:
                textures[str(name)] = unreal.MaterialEditingLibrary.get_material_instance_texture_parameter_value(instance, name)
            except Exception:
                pass
        for name in unreal.MaterialEditingLibrary.get_scalar_parameter_names(instance):
            try:
                scalars[str(name)] = unreal.MaterialEditingLibrary.get_material_instance_scalar_parameter_value(instance, name)
            except Exception:
                pass
        for name in unreal.MaterialEditingLibrary.get_vector_parameter_names(instance):
            try:
                vectors[str(name)] = unreal.MaterialEditingLibrary.get_material_instance_vector_parameter_value(instance, name)
            except Exception:
                pass
        for name in unreal.MaterialEditingLibrary.get_static_switch_parameter_names(instance):
            try:
                switches[str(name)] = unreal.MaterialEditingLibrary.get_material_instance_static_switch_parameter_value(instance, name)
            except Exception:
                pass
    except Exception as error:
        unreal.log_warning("VP_MATERIAL_CAPTURE_FAILED " + instance.get_name() + " " + str(error))
    unreal.log("VP_MATERIAL_CAPTURE " + instance.get_name() +
               " textures=" + ",".join(sorted(textures)) +
               " scalars=" + ",".join(sorted(scalars)) +
               " vectors=" + ",".join(sorted(vectors)) +
               " switches=" + ",".join(sorted(switches)))
    return textures, scalars, vectors, switches


def _apply(instance, textures, scalars, vectors, switches):
    failed = 0
    for name, value in textures.items():
        if value is None:
            continue
        try:
            unreal.MaterialEditingLibrary.set_material_instance_texture_parameter_value(instance, name, value)
        except Exception:
            failed += 1
    for name, value in scalars.items():
        try:
            unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(instance, name, value)
        except Exception:
            failed += 1
    for name, value in vectors.items():
        try:
            unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(instance, name, value)
        except Exception:
            failed += 1
    for name, value in switches.items():
        try:
            unreal.MaterialEditingLibrary.set_material_instance_static_switch_parameter_value(instance, name, bool(value))
        except Exception:
            failed += 1
    return failed


def _parameter_names(asset):
    return (
        {str(n) for n in unreal.MaterialEditingLibrary.get_texture_parameter_names(asset)},
        {str(n) for n in unreal.MaterialEditingLibrary.get_scalar_parameter_names(asset)},
        {str(n) for n in unreal.MaterialEditingLibrary.get_vector_parameter_names(asset)},
        {str(n) for n in unreal.MaterialEditingLibrary.get_static_switch_parameter_names(asset)},
    )


def rebuild(manifest, roots):
    """Create the masters and reparent every imported MaterialInstanceConstant that has a source material record."""
    masters = {}
    blend_by_name = _blend_map(manifest)
    switches_by_name = _switch_values(manifest)
    switch_names = set()
    for part in manifest.get("Parts") or []:
        for material in part.get("Materials") or []:
            for switch in material.get("Switches") or []:
                name = switch.partition("=")[0]
                if name:
                    switch_names.add(name)
    for material in (manifest.get("Map") or {}).get("OverrideMaterials") or []:
        for switch in material.get("Switches") or []:
            name = switch.partition("=")[0]
            if name:
                switch_names.add(name)
    # Interchange also creates glTF switches (bHasBaseColorTexture, ...) on the imported instances. The portable
    # master must declare them too, otherwise every map instance would keep its Interchange parent because those
    # overrides are "missing" from the master.
    seen_switch_assets = set()
    extra_textures, extra_scalars, extra_vectors = set(), set(), set()
    fixed_textures, fixed_scalars, fixed_vectors = set(TEXTURES), set(SCALARS), set(VECTORS)
    for root in roots:
        for path in unreal.EditorAssetLibrary.list_assets(root, recursive=True):
            if path in seen_switch_assets:
                continue
            seen_switch_assets.add(path)
            asset = unreal.EditorAssetLibrary.load_asset(path)
            if isinstance(asset, unreal.MaterialInstanceConstant):
                for name in unreal.MaterialEditingLibrary.get_static_switch_parameter_names(asset):
                    switch_names.add(str(name))
                for name in unreal.MaterialEditingLibrary.get_texture_parameter_names(asset):
                    if str(name) not in fixed_textures:
                        extra_textures.add(str(name))
                for name in unreal.MaterialEditingLibrary.get_scalar_parameter_names(asset):
                    if str(name) not in fixed_scalars:
                        extra_scalars.add(str(name))
                for name in unreal.MaterialEditingLibrary.get_vector_parameter_names(asset):
                    if str(name) not in fixed_vectors:
                        extra_vectors.add(str(name))
    # A name can only be one parameter type on a material.
    extra_scalars -= extra_textures
    extra_vectors -= extra_textures
    extra_vectors -= extra_scalars
    switch_names = sorted(switch_names)
    converted, failed = 0, 0
    seen = set()
    for root in roots:
        for path in unreal.EditorAssetLibrary.list_assets(root, recursive=True):
            if path in seen:
                continue
            seen.add(path)
            instance = unreal.EditorAssetLibrary.load_asset(path)
            if not isinstance(instance, unreal.MaterialInstanceConstant):
                continue
            blend = blend_by_name.get(instance.get_name().lower())
            old_parent = instance.get_editor_property("Parent")
            old_name = old_parent.get_name() if old_parent else ""
            if old_name.startswith("M_VP_"):
                # Re-import: the instance already points at our master; keep its blend family instead of falling back
                # to Opaque because the source manifest only has the original Interchange parent name.
                if "Masked" in old_name:
                    blend = "Masked"
                elif "Translucent" in old_name:
                    blend = "Translucent"
                elif "Additive" in old_name:
                    blend = "Additive"
                else:
                    blend = "Opaque"
            elif blend is None:
                # Not a material this manifest knows about: leave its existing parent alone.
                unreal.log("VP_MATERIAL_SKIP_UNKNOWN " + instance.get_name() + " parent=" + old_name)
                continue
            blend = blend_family(blend)
            two_sided = "_DS" in old_name
            key = (blend, two_sided)
            if key not in masters:
                masters[key] = create_master(blend, two_sided, switch_names, extra_textures, extra_scalars,
                                             extra_vectors)
            master = masters.get(key)
            if master is None:
                failed += 1
                continue
            textures, scalars, vectors, switches = _capture(instance)
            master_textures, master_scalars, master_vectors, master_switches = _parameter_names(master)
            missing_names = (
                [name for name in textures if name not in master_textures] +
                [name for name in scalars if name not in master_scalars] +
                [name for name in vectors if name not in master_vectors] +
                [name for name in switches if name not in master_switches]
            )
            if missing_names:
                unreal.log_warning("VP_MATERIAL_MISSING_PARAMS " + instance.get_name() + " " +
                                   ",".join(sorted(missing_names)) + " (kept its old parent)")
                failed += 1
                continue
            try:
                unreal.MaterialEditingLibrary.set_material_instance_parent(instance, master)
                if instance.get_editor_property("Parent") != master:
                    unreal.log_warning("VP_MATERIAL_PARENT_FAILED " + instance.get_name())
                    failed += 1
                    continue
                missing = _apply(instance, textures, scalars, vectors, switches)
                source_switches = switches_by_name.get(instance.get_name().lower(), {})
                for switch_name, switch_value in source_switches.items():
                    try:
                        unreal.MaterialEditingLibrary.set_material_instance_static_switch_parameter_value(
                            instance, switch_name, bool(switch_value))
                        switches[switch_name] = bool(switch_value)
                    except Exception:
                        missing += 1
                unreal.MaterialEditingLibrary.update_material_instance(instance)
                instance.modify()
                saved = unreal.EditorAssetLibrary.save_asset(instance.get_path_name(), only_if_is_dirty=False)
                converted += 1
                unreal.log("VP_MATERIAL_PARENT " + instance.get_name() + " " +
                           (old_parent.get_name() if old_parent else "null") + " -> " + master.get_name() +
                           " blend=" + blend + " textures=" + str(len(textures)) + " scalars=" + str(len(scalars)) +
                           " vectors=" + str(len(vectors)) + " switches=" + str(len(switches)) +
                           " missing=" + str(missing) + " saved=" + str(saved))
            except Exception as error:
                unreal.log_warning("VP_MATERIAL_PARENT_FAILED " + instance.get_name() + " " + str(error))
                failed += 1
    unreal.log("VP_MATERIAL_SUMMARY converted=" + str(converted) + " failed=" + str(failed) +
               " masters=" + ",".join(m.get_name() for m in masters.values() if m is not None))
    return {"converted": converted, "failed": failed,
            "masters": [m.get_path_name() for m in masters.values() if m is not None]}
